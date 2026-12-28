"""Actual RTL customer discovery/profile and owner approval browser acceptance via scoped WSS."""
import argparse,urllib.parse
from playwright.sync_api import sync_playwright,expect
parser=argparse.ArgumentParser()
parser.add_argument('--base',required=True)
parser.add_argument('--chromium',required=True)
args=parser.parse_args()
base=args.base.rstrip('/')
parsed=urllib.parse.urlsplit(base)
assert parsed.scheme=='https' and parsed.hostname in ('localhost','127.0.0.1')
expect.set_options(timeout=30000)
watch="""(()=>{const Real=window.WebSocket;window.membershipSockets=[];window.membershipHints=[];
 window.WebSocket=class extends Real{constructor(...a){super(...a);window.membershipSockets.push(this);this.addEventListener('message',e=>window.membershipHints.push(e.data));}};})()"""
def wait_socket(page):
    page.wait_for_function('membershipSockets.some(s=>s.readyState===WebSocket.OPEN)',timeout=20000)
def hint_count(page):
    return page.evaluate("membershipHints.filter(x=>x==='membership.changed').length")
def wait_hint(page,count):
    page.wait_for_function("count=>membershipHints.filter(x=>x==='membership.changed').length===count",arg=count,timeout=15000)
    assert page.evaluate("membershipHints.every(x=>['membership.changed','booking.changed','sync'].includes(x))")
with sync_playwright() as pw:
    launch_args=['--no-sandbox','--disable-dev-shm-usage','--disable-gpu','--single-process']
    browser=pw.chromium.launch(executable_path=args.chromium,args=launch_args)
    outsider=pw.chromium.launch(executable_path=args.chromium,args=launch_args)
    ctx=browser.new_context(ignore_https_errors=True,locale='fa-IR',timezone_id='Asia/Tehran',viewport={'width':390,'height':844})
    foreign_ctx=outsider.new_context(ignore_https_errors=True,locale='fa-IR',timezone_id='Asia/Tehran')
    def page_for(context=ctx):
        p=context.new_page();p.add_init_script(watch);return p
    def login(role,mobile,context=ctx):
        p=page_for(context)
        p.goto(base+'/#/'+role+'/login')
        p.get_by_role('textbox',name='شماره موبایل').fill(mobile)
        with p.expect_response(lambda r:r.url.endswith('/api/v1/identity/otp/request') and r.request.method=='POST') as res:
            p.get_by_role('button',name='دریافت کد ورود').click()
        expect(p.get_by_role('textbox',name='کد چهار رقمی ورود')).to_have_value(res.value.json()['testCode'])
        p.get_by_role('button',name='تأیید',exact=True).click()
        expect(p).to_have_url(base+'/#/'+role+'/home')
        return p
    provider=login('provider','09000002001')
    businesses=provider.evaluate("""async()=>await (await fetch('/api/v1/workspace/businesses',{headers:{'X-PerTime-Panel':'provider'}})).json()""")
    business=businesses[0]
    provider.goto(base+f'/#/provider/relationships?businessId={business["id"]}')
    wait_socket(provider)
    provider_inbox=page_for();provider_inbox.goto(base+'/#/provider/notifications');wait_socket(provider_inbox)
    foreign=login('provider','09000002002',foreign_ctx)
    foreign.goto(base+'/#/provider/relationships');wait_socket(foreign)
    customer=login('customer','09000001973')
    customer.goto(base+'/#/customer/businesses')
    customer.get_by_role('searchbox').fill(business['name'])
    card=customer.locator(f'.directory-card-wrap[data-business-id="{business["id"]}"]')
    expect(card).to_have_attribute('data-member','false')
    card.get_by_role('link',name='پروفایل '+business['name']).click()
    expect(customer.get_by_role('heading',name=business['name'],exact=True)).to_be_visible()
    wait_socket(customer)
    directory=page_for();directory.goto(base+'/#/customer/businesses')
    directory.get_by_role('searchbox').fill(business['name'])
    directory_card=directory.locator(f'.directory-card-wrap[data-business-id="{business["id"]}"]')
    expect(directory_card).to_have_attribute('data-member','false')
    wait_socket(directory)
    customer_inbox=page_for();customer_inbox.goto(base+'/#/customer/notifications');wait_socket(customer_inbox)
    expect(customer.get_by_role('button',name='درخواست عضویت',exact=True)).to_be_visible()
    customer.get_by_role('button',name='درخواست عضویت',exact=True).click()
    with customer.expect_response(lambda r:'/customer/relationships/request' in r.url and r.request.method=='POST') as req:
        customer.get_by_role('button',name='تأیید و ارسال درخواست').click()
    assert req.value.status==200
    rid=req.value.json()['id']
    expect(customer.get_by_text('در انتظار تأیید کسب‌وکار',exact=True)).to_be_visible()
    wait_hint(customer,1);wait_hint(provider,1);wait_hint(directory,1);wait_hint(provider_inbox,1)
    expect(directory_card).to_contain_text('در انتظار تأیید کسب‌وکار')
    # Incoming owner list and inbox update automatically; no manual navigation, refresh, or reload.
    row=provider.locator('.request-card').filter(has_text='••••1973')
    expect(row.get_by_text('درخواست مشتری',exact=False)).to_be_visible()
    expect(provider_inbox.get_by_text('درخواست عضویت از مشتری',exact=True)).to_be_visible()
    row.get_by_role('button',name='پذیرش درخواست').click()
    with provider.expect_response(lambda r:'/relationships/' in r.url and '/decision' in r.url and r.request.method=='POST') as dec:
        row.get_by_role('button',name='تأیید انتخاب').click()
    assert dec.value.status==204
    expect(row.get_by_text('تأیید شده',exact=True)).to_be_visible()
    wait_hint(customer,2);wait_hint(provider,2);wait_hint(directory,2);wait_hint(customer_inbox,2)
    expect(customer.get_by_text('عضو هستید',exact=True)).to_be_visible()
    expect(customer.get_by_role('link',name='مشاهده جزئیات عضویت')).to_be_visible()
    expect(directory_card).to_have_attribute('data-member','true')
    expect(customer_inbox.get_by_text('عضویت شما تأیید شد',exact=True)).to_be_visible()
    # An authorized idempotent approval neither broadcasts nor creates another event.
    status=provider.evaluate("""async path=>(await fetch(path,{method:'POST',headers:{'Content-Type':'application/json','X-PerTime-Panel':'provider','X-PerTime-Workspace':'1'},body:JSON.stringify({state:'granted'})})).status""",f'/api/v1/workspace/businesses/{business["id"]}/relationships/{rid}/decision')
    assert status==204
    provider.wait_for_timeout(800)
    assert hint_count(provider)==2 and hint_count(customer)==2 and hint_count(foreign)==0
    customer.get_by_role('link',name='بازگشت',exact=True).click()
    expect(customer).to_have_url(base+'/#/customer/businesses')
    expect(card).to_have_attribute('data-member','true')
    browser.close();outsider.close()
print('Real Chromium public profile, customer consent, owner decision, scoped membership.changed WSS, automatic directory and inbox refresh, no duplicate/foreign event and correct back navigation passed.')
