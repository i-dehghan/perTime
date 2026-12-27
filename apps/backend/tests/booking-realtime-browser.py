"""Actual HTTPS websocket booking fanout and scoped read model, SQLite or PostgreSQL acceptance only."""
import argparse
import base64
import http.client
import ssl
import secrets
from datetime import datetime, timedelta, timezone
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright, expect

parser=argparse.ArgumentParser()
parser.add_argument('--base',required=True)
parser.add_argument('--chromium',required=True)
parser.add_argument('--sqlite',action='store_true')
args=parser.parse_args()
address=urlparse(args.base)
assert address.scheme=='https' and address.hostname in ('localhost','127.0.0.1')
base=args.base+'/api/v1'
expect.set_options(timeout=30000)
headers=lambda role:{'X-PerTime-Panel':role,'X-PerTime-Identity':'1','X-PerTime-Workspace':'1'}
api_pages={}
def call(ctx,role,path,body=None,status=200):
    # Use real browser fetch even through the separate Angular dev server, avoiding
    # Node API request transport reusing a closed proxy connection. Never retry writes.
    if ctx not in api_pages:
        api_pages[ctx]=ctx.new_page()
        api_pages[ctx].goto(args.base+'/health/live')
    response=api_pages[ctx].evaluate("""async ({path,headers,body})=>{
        const options={method:body===null?'GET':'POST',credentials:'same-origin',cache:'no-store',headers};
        if(body!==null){options.headers['Content-Type']='application/json';options.body=JSON.stringify(body);}
        const r=await fetch(path,options);
        return {status:r.status,text:await r.text()};
    }""",{'path':'/api/v1'+path,'headers':headers(role),'body':body})
    assert response['status']==status,(path,response['status'],status)
    if response['status']==200:
        import json
        return json.loads(response['text'])
    return None

def login(ctx,role,mobile):
    otp=call(ctx,role,'/identity/otp/request',{'mobile':mobile,'role':role})
    assert len(otp['testCode'])==4
    me=call(ctx,role,'/identity/otp/verify',{'mobile':mobile,'role':role,'challengeId':otp['challengeId'],'code':otp['testCode']})
    assert me['role']==role

def ws(page,role):
    page.evaluate("""role=>{
      window.bookingHints=[];
      window.bookingSocket=new WebSocket(location.origin.replace(/^https:/,'wss:')+'/api/v1/realtime/'+role);
      window.bookingSocket.onmessage=e=>window.bookingHints.push(e.data);
    }""",role)
    page.wait_for_function('bookingSocket.readyState===WebSocket.OPEN',timeout=15000)

def event_count(page):
    return page.evaluate("bookingHints.filter(x=>x==='booking.changed').length")

def wait_count(page,count):
    page.wait_for_function("count=>bookingHints.filter(x=>x==='booking.changed').length===count",arg=count,timeout=10000)
    assert page.evaluate("bookingHints.every(x=>x==='booking.changed'||x==='sync')")

def socket_rejected(page,role):
    code=page.evaluate("""role=>new Promise(resolve=>{
      const s=new WebSocket(location.origin.replace(/^https:/,'wss:')+'/api/v1/realtime/'+role);
      s.onopen=()=>{s.close();resolve('unexpected-open');};
      s.onclose=()=>resolve('closed');
      setTimeout(()=>resolve('timeout'),5000);
    })""",role)
    assert code=='closed',code

with sync_playwright() as pw:
    # Chromium single-process mode may reuse network/cookie state across contexts.
    # Model independent devices as separate browser processes, not same-process contexts.
    browsers=[pw.chromium.launch(executable_path=args.chromium,args=['--no-sandbox','--disable-dev-shm-usage','--disable-gpu','--single-process']) for _ in range(4)]
    customer=browsers[0].new_context(ignore_https_errors=True,locale='fa-IR',timezone_id='Asia/Tehran',viewport={'width':390,'height':844})
    provider=browsers[1].new_context(ignore_https_errors=True,locale='fa-IR',timezone_id='Asia/Tehran',viewport={'width':390,'height':844})
    outsider=browsers[2].new_context(ignore_https_errors=True,locale='fa-IR',timezone_id='Asia/Tehran')
    anonymous=browsers[3].new_context(ignore_https_errors=True)
    mode=call(customer,'customer','/identity/access-mode')
    assert mode['testAuthentication'] is True
    # Independent existing fixture identities avoid the preceding OTP
    # browser regression's cooldown on customer one/provider one.
    login(customer,'customer','09000001002')
    login(provider,'provider','09000002004')
    login(outsider,'provider','09000002005')
    prefix='/workspace' if args.sqlite else '/operations'
    owned=call(provider,'provider',prefix+('/businesses' if args.sqlite else '/provider/businesses'))
    businesses=call(customer,'customer',prefix+'/customer/businesses')
    if args.sqlite:businesses=businesses['businesses']
    business=next(b['id'] for b in owned if b['id'] in [c['id'] for c in businesses])
    opts=call(customer,'customer',f'{prefix}/customer/businesses/{business}/booking-options')
    service=opts['services'][0]['id']
    def reserve_slot(offset):
        for delta in range(offset,offset+14):
            date=(datetime.now(timezone(timedelta(hours=3.5))).date()+timedelta(days=delta)).isoformat()
            rows=call(customer,'customer',f'{prefix}/customer/businesses/{business}/booking-availability?date={date}&slots=true&serviceId={service}')
            if rows:
                chosen=next((x for x in rows if x.get('available',x.get('isAvailable',True))),None)
                if chosen:return {'businessId':business,'serviceId':service,'date':date,'start':chosen['start'],'end':chosen['end']}
        raise AssertionError('No valid future slot for isolated fixture')
    create=prefix+('/customer/bookings' if args.sqlite else f'/customer/businesses/{business}/bookings')
    cp=customer.new_page();pp=provider.new_page();foreign=outsider.new_page();anon=anonymous.new_page()
    # Observe the actual component's socket and explicitly close it later to
    # exercise automatic client reconnect and the authorized read-model reload.
    cp.add_init_script("""(()=>{const Real=window.WebSocket;window.componentSockets=[];
        window.WebSocket=class extends Real{constructor(...a){super(...a);window.componentSockets.push(this);}};})()""")
    cp.goto(args.base+f'/#/customer/appointments?business={business}')
    pp.goto(args.base+'/#/provider/requests')
    expect(cp.locator('pertime-booking-panel')).to_be_visible()
    expect(pp.locator('pertime-booking-panel')).to_be_visible()
    select=pp.locator('pertime-booking-panel select').first
    expect(select.locator(f'option[value="{business}"]')).to_have_count(1)
    select.select_option(str(business))
    expect(cp.locator('.booking-record').first).to_be_visible()
    expect(pp.locator('.booking-record').first).to_be_visible()
    # Raw inspect-only sockets run alongside real Angular component sockets.
    cp.wait_for_function("componentSockets.some(s=>s.url.endsWith('/customer')&&s.readyState===WebSocket.OPEN)",timeout=15000)
    ws(cp,'customer');ws(pp,'provider')
    foreign.goto(args.base+'/health/live');ws(foreign,'provider')
    anon.goto(args.base+'/health/live');socket_rejected(anon,'customer')
    socket_rejected(foreign,'customer')
    # A logged-in cookie is insufficient for a cross-origin handshake. The
    # browser request client may omit SameSite cookies for a foreign Origin;
    # use the exact same synthetic role cookie in both explicit HTTPS requests.
    cookie_name='__Host-pertime-local-customer' if args.sqlite else '__Host-pertime-session-customer'
    role_cookies=[c['value'] for c in customer.cookies(args.base) if c['name']==cookie_name]
    assert len(role_cookies)==1,'Expected exactly one authenticated customer role cookie'
    def handshake(origin):
        # Only the isolated loopback test host uses a temporary self-signed cert.
        conn=http.client.HTTPSConnection(address.hostname,address.port or 443,context=ssl._create_unverified_context(),timeout=10)
        try:
            conn.request('GET','/api/v1/realtime/customer',headers={
                'Cookie':f'{cookie_name}={role_cookies[0]}','Origin':origin,'Connection':'Upgrade','Upgrade':'websocket',
                'Sec-WebSocket-Version':'13','Sec-WebSocket-Key':base64.b64encode(secrets.token_bytes(16)).decode('ascii')})
            return conn.getresponse().status
        finally:
            conn.close()
    same=handshake(f'{address.scheme}://{address.netloc}')
    assert same==101,('Authenticated same-origin control',same)
    cross=handshake('https://foreign.invalid')
    # PostgreSQL acceptance runs in the isolated SandboxAuthentication mode:
    # SessionAuthenticationHandler calls IsLocalRequest and rejects the foreign
    # Origin before the endpoint, returning 401. SQLite reaches the endpoint's
    # explicit SameOrigin guard and returns 403. Neither may upgrade the socket.
    expected_denial=403 if args.sqlite else 401
    assert cross==expected_denial,('Authenticated foreign-origin denial',cross,expected_denial)
    same_after=handshake(f'{address.scheme}://{address.netloc}')
    assert same_after==101,('Authenticated cookie still valid after foreign rejection',same_after)
    # UI lists and both socket streams must react without navigation or clicking refresh.
    customer_pending=cp.locator('.booking-status[data-state="pending"]')
    provider_pending=pp.locator('.booking-status[data-state="pending"]')
    old_customer=customer_pending.count();old_provider=provider_pending.count()
    booking=call(customer,'customer',create,reserve_slot(25))['id']
    wait_count(cp,1);wait_count(pp,1)
    expect(customer_pending).to_have_count(old_customer+1)
    expect(provider_pending).to_have_count(old_provider+1)
    status_path=f'{prefix}/{"" if args.sqlite else "provider/"}businesses/{business}/bookings/{booking}/status'
    call(outsider,'provider',status_path,{'status':'accepted'},404)
    assert event_count(cp)==1 and event_count(pp)==1 and event_count(foreign)==0
    c_accepted=cp.locator('.booking-status[data-state="accepted"]')
    p_accepted=pp.locator('.booking-status[data-state="accepted"]')
    c_before=c_accepted.count();p_before=p_accepted.count()
    # Actual notification surfaces must update live as well as booking lists.
    cn=customer.new_page();pn=provider.new_page()
    cn.goto(args.base+'/#/customer/notifications');pn.goto(args.base+'/#/provider/notifications')
    expect(cn.locator('.notice-controls button').last).to_be_enabled()
    expect(pn.locator('.notice-controls button').last).to_be_enabled()
    c_notices=cn.locator('article .notice-copy strong').filter(has_text='تأیید نوبت')
    p_notices=pn.locator('article .notice-copy strong').filter(has_text='تأیید نوبت')
    c_notice_before=c_notices.count();p_notice_before=p_notices.count()
    call(provider,'provider',status_path,{'status':'accepted'},204 if args.sqlite else 200)
    wait_count(cp,2);wait_count(pp,2)
    expect(c_accepted).to_have_count(c_before+1);expect(p_accepted).to_have_count(p_before+1)
    expect(c_notices).to_have_count(c_notice_before+1);expect(p_notices).to_have_count(p_notice_before+1)
    # Duplicate acknowledged command does not create another event or socket hint.
    call(provider,'provider',status_path,{'status':'accepted'},204 if args.sqlite else 200)
    cp.wait_for_timeout(350)
    assert event_count(cp)==2 and event_count(pp)==2 and event_count(foreign)==0
    # Disconnect Angular's original socket, keep the inspect-only socket and
    # cancel in that gap. Reconnect's onopen must reload the canonical status.
    cp.evaluate("""()=>{const s=componentSockets.find(s=>s!==bookingSocket&&s.url.endsWith('/customer')&&s.readyState===WebSocket.OPEN);if(!s)throw Error('Missing component socket');s.close();}""")
    cancel=prefix+(f'/customer/bookings/{booking}/cancel' if args.sqlite else f'/customer/businesses/{business}/bookings/{booking}/cancel')
    c_cancelled=cp.locator('.booking-status[data-state="cancelled"]');p_cancelled=pp.locator('.booking-status[data-state="cancelled"]')
    c_before=c_cancelled.count();p_before=p_cancelled.count()
    c_cancel_notices=cn.locator('article .notice-copy strong').filter(has_text='لغو نوبت')
    p_cancel_notices=pn.locator('article .notice-copy strong').filter(has_text='لغو نوبت')
    c_notice_before=c_cancel_notices.count();p_notice_before=p_cancel_notices.count()
    call(customer,'customer',cancel,{},204 if args.sqlite else 200)
    wait_count(cp,3);wait_count(pp,3)
    cp.wait_for_function("componentSockets.length>=3&&componentSockets.at(-1).readyState===WebSocket.OPEN",timeout=10000)
    expect(c_cancelled).to_have_count(c_before+1);expect(p_cancelled).to_have_count(p_before+1)
    expect(c_cancel_notices).to_have_count(c_notice_before+1);expect(p_cancel_notices).to_have_count(p_notice_before+1)
    # Persisted, role-specific notices exist for both sides, with no simulation request.
    def notices(ctx,role):
        return call(ctx,role,prefix+('/notifications' if args.sqlite else f'/{role}/notifications'))
    def kinds(ctx,role):
        return [r.get('action') if args.sqlite else r['kind'] for r in notices(ctx,role)]
    for role,ctx in [('customer',customer),('provider',provider)]:
        actions=kinds(ctx,role)
        for action in ['accepted','cancelled']:
            assert action in actions if args.sqlite else f'booking_{role}_{action}' in actions
    assert event_count(foreign)==0
    # A fresh logged-out connection cannot open; a still-connected old session
    # must also close before it can receive another committed change.
    second=call(customer,'customer',create,reserve_slot(35))['id']
    wait_count(cp,4);wait_count(pp,4)
    call(customer,'customer','/identity/logout',{},204)
    expired=customer.new_page();expired.goto(args.base+'/health/live');socket_rejected(expired,'customer')
    second_status=f'{prefix}/{"" if args.sqlite else "provider/"}businesses/{business}/bookings/{second}/status'
    call(provider,'provider',second_status,{'status':'rejected'},204 if args.sqlite else 200)
    wait_count(pp,5)
    cp.wait_for_function('bookingSocket.readyState===WebSocket.CLOSED',timeout=15000)
    assert event_count(cp)==4 and event_count(foreign)==0
    print('Actual role-scoped WSS: both booking panels refreshed on create, confirm, cancel and reconnect; duplicate, foreign, anonymous, cross-origin and logged-out socket blocked; durable notices verified.')
    for browser in browsers:browser.close()
