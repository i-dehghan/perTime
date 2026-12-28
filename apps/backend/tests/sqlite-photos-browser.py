"""Verify actual SQLite business photos in Figma-derived customer card/detail and provider editor."""
import argparse
import re
import urllib.parse
from playwright.sync_api import sync_playwright, expect

parser=argparse.ArgumentParser()
parser.add_argument('--base',required=True)
parser.add_argument('--chromium',required=True)
args=parser.parse_args()
base=args.base.rstrip('/')
address=urllib.parse.urlsplit(base)
assert address.scheme=='https' and address.hostname in ('localhost','127.0.0.1')
expect.set_options(timeout=30000)
with sync_playwright() as playwright:
    browser=playwright.chromium.launch(executable_path=args.chromium,args=['--no-sandbox','--disable-dev-shm-usage','--disable-gpu','--single-process'])
    context=browser.new_context(ignore_https_errors=True,locale='fa-IR',timezone_id='Asia/Tehran',viewport={'width':390,'height':844})
    page=context.new_page()
    def enter(role,mobile):
        page.goto(base+f'/#/{role}/login')
        page.get_by_role('textbox',name='شماره موبایل').fill(mobile)
        with page.expect_response(lambda r:r.url.endswith("/api/v1/identity/otp/request") and r.request.method=="POST") as otp_response:
            page.get_by_role('button',name='دریافت کد ورود').click()
        fixture_code=otp_response.value.json()["testCode"]
        expect(page.get_by_role('textbox',name='کد چهار رقمی ورود')).to_have_value(fixture_code)
        page.get_by_role('button',name='تأیید',exact=True).click()
        expect(page).to_have_url(base+f'/#/{role}/home')
    # Synthetic scenario membership has already been accepted by sqlite-scenario-api.py.
    enter('customer','09000003990')
    enter('provider','09000003991')
    # Hold the first real discovery request to inspect its in-flight skeleton,
    # then shrink real page size so the isolated fixture needs infinite scrolling.
    pending=[]
    requested=[]
    pattern='**/api/v1/workspace/customer/explore?*'
    def paged_request(route):
        parts=urllib.parse.urlsplit(route.request.url)
        query=urllib.parse.parse_qs(parts.query)
        query['size']=['2']
        url=urllib.parse.urlunsplit(parts._replace(query=urllib.parse.urlencode(query,doseq=True)))
        requested.append(query)
        if len(requested)==1: pending.append((route,url))
        else: route.continue_(url=url)
    page.route(pattern,paged_request)
    page.goto(base+'/#/customer/businesses',wait_until='domcontentloaded')
    expect(page.locator('.explore-skeleton').first).to_be_visible(timeout=30000)
    for _ in range(50):
        if pending: break
        page.wait_for_timeout(100)
    assert len(pending)==1
    pending[0][0].continue_(url=pending[0][1])
    cards=page.locator('.directory-card-wrap')
    expect(cards.first).to_have_attribute('data-member','true')
    # Scroll to the actual bottom of the mobile page. The next request must
    # include the backend cursor, not download an unbounded directory.
    page.evaluate('window.scrollTo(0,document.documentElement.scrollHeight)')
    expect(page.locator('.directory-card-wrap[data-member="false"]').first).to_be_visible()
    assert len(requested)>1 and requested[1]['afterMember']==['true'] and requested[1]['afterId']
    ids=cards.evaluate_all('(cards)=>cards.map(c=>c.dataset.businessId)')
    assert len(ids)==len(set(ids))
    assert cards.first.get_attribute('data-member')=='true'
    public=page.locator('.directory-card-wrap[data-member="false"]').first
    # A nonmember may open the one allowed public profile, never private details,
    # member-only actions or an uploaded photo.
    expect(public.locator('a')).to_have_count(1)
    expect(public.locator('a[href*="#/customer/business-profile?business="]')).to_have_count(1)
    expect(public.locator('button,.business-card-photo,a[href*="/customer/details"]')).to_have_count(0)
    # Changing search after multiple pages must reset the cursor and filter
    # on the server, including rows not yet downloaded.
    page.get_by_role('searchbox',name='جستجوی کسب‌وکار').fill('مرکز تعویض روغن راه روشن')
    expect(cards).to_have_count(1)
    expect(cards.first).to_contain_text('مرکز تعویض روغن راه روشن')
    assert requested[-1].get('query')==['مرکز تعویض روغن راه روشن'] and 'afterId' not in requested[-1]
    page.get_by_role('searchbox',name='جستجوی کسب‌وکار').fill('')
    expect(page.locator('.directory-grid .business-card-photo')).to_have_count(2)
    page.unroute(pattern,paged_request)
    print('SQLite mobile explore: actual cursor requests, skeleton, member-first ordering, unique cards, server-side search and private controls all passed.')
    images=page.locator('.directory-grid .business-card-photo')
    expect(images).to_have_count(2,timeout=30000)
    for i in range(2):
        image=images.nth(i)
        image.scroll_into_view_if_needed()
        expect(image).to_be_visible()
        page.wait_for_function('(img)=>img.complete && img.naturalWidth>0',arg=image.element_handle())
    page.locator('.directory-grid .business-card-copy').first.click()
    photo=page.locator('.business-detail-photo')
    expect(photo).to_be_visible()
    page.wait_for_function('(img)=>img.complete && img.naturalWidth>0',arg=photo.element_handle())
    page.goto(base+'/#/provider/setup')
    editor=page.locator('.business-photo-editor img')
    expect(editor).to_be_visible(timeout=30000)
    page.wait_for_function('(img)=>img.complete && img.naturalWidth>0',arg=editor.element_handle())
    assert len({c['name'] for c in context.cookies()} & {'__Host-pertime-local-customer','__Host-pertime-local-provider'})==2
    print('SQLite mobile browser: both customer photo cards, detail and owner editor loaded actual private database images with parallel panel sessions.')
    # Log only the synthetic booking availability path and allowlisted query keys.
    # This helps diagnose browser / service-worker request timing without logging cookies.
    observed_availability=[]
    def record_availability(request):
        parts=urllib.parse.urlsplit(request.url)
        if request.method=='GET' and parts.path.endswith('/booking-availability'):
            query=urllib.parse.parse_qs(parts.query)
            entry=(parts.path,{k:v for k,v in query.items() if k in ('date','serviceId','slots','exclude')})
            observed_availability.append(entry)
            print('Observed synthetic booking availability:',entry,flush=True)
    context.on('request',record_availability)
    # Use the product's actual Jalali selector and customer booking form for both services.
    for business,service,closing,start,end in [('آرایشگاه مردانه سرو','اصلاح ساده','۱۹:۰۰','15:00','15:30'),('مرکز تعویض روغن راه روشن','تعویض فیلتر هوا','۲۰:۰۰','16:00','16:30')]:
        page.goto(base+'/#/customer/businesses')
        page.locator('.business-card-copy').filter(has_text=business).click()
        hours=page.locator('.work-hours-detail')
        expect(hours).to_be_visible(timeout=30000)
        expect(hours.locator('div').filter(has_text='جمعه')).to_contain_text('۱۰:۰۰ تا '+closing)
        page.get_by_role('link',name='رزرو نوبت').click()
        expect(page.get_by_role('heading',name='رزرو و نوبت‌های من')).to_be_visible()
        expect(page.get_by_role('button',name='ارسال درخواست')).to_be_disabled()
        expect(page.get_by_text('برای ثبت درخواست، خدمت و تاریخ شمسی را انتخاب کنید.')).to_be_visible()
        page.get_by_label('خدمت',exact=True).select_option(label=service)
        expect(page.get_by_role('button',name='ارسال درخواست')).to_be_disabled()
        picker=page.locator('pertime-jalali-picker')
        picker.get_by_role('button',name='انتخاب تاریخ شمسی').click()
        expect(picker.locator('button[data-date]').first).to_be_visible()
        today=page.evaluate("()=>new Intl.DateTimeFormat('en-CA',{timeZone:'Asia/Tehran',year:'numeric',month:'2-digit',day:'2-digit'}).format(new Date())")
        past=picker.locator('button[data-date]').evaluate_all("(els,today)=>els.filter(e=>e.dataset.date<today).every(e=>e.disabled)",today)
        assert past,'Past dates must not be selectable'
        # Match the actual calendar date, not localized ICU aria text.
        target=page.evaluate("""()=>{const d=new Date();d.setDate(d.getDate()+2);return [d.getFullYear(),String(d.getMonth()+1).padStart(2,'0'),String(d.getDate()).padStart(2,'0')].join('-')}""")
        day=picker.locator(f'button[data-date="{target}"]:not([disabled])')
        if not day.count():
            picker.get_by_role('button',name='ماه بعد').click()
        expect(day).to_be_visible()
        day.click()
        expect(page.locator('.booking-panel form')).to_contain_text('۱۰:۰۰ صبح تا '+('۷:۰۰ شب' if closing=='۱۹:۰۰' else '۸:۰۰ شب'))
        expect(page.get_by_role('button',name='ارسال درخواست')).to_be_disabled()
        expect(page.get_by_label('ساعت شروع')).to_have_count(0)
        expect(page.get_by_label('ساعت پایان')).to_have_count(0)
        tile=page.locator(f'.hour-tiles button[data-start="{start}"][data-end="{end}"]')
        expect(tile).to_be_visible()
        assert 'AM' not in tile.inner_text() and 'PM' not in tile.inner_text()
        tile.click()
        expect(tile).to_have_attribute('aria-pressed','true')
        expect(page.get_by_role('button',name='ارسال درخواست')).to_be_enabled()
        with page.expect_response(lambda r:r.url.endswith('/api/v1/workspace/customer/bookings') and r.request.method=='POST') as creation:
            page.get_by_role('button',name='ارسال درخواست').click()
        created=creation.value
        assert created.ok,(created.status,created.text())
        booking=created.request.post_data_json
        assert (booking['date'],booking['start'],booking['end'])==(target,start,end),booking
        expect(page.get_by_text('درخواست نوبت ثبت شد؛ تأیید خدمات‌دهنده لازم است.')).to_be_visible(timeout=30000)
        expect(page.locator('.booking-panel article').filter(has_text=service)).to_contain_text('در انتظار تأیید')
        # A committed create retains the selected date and service and refreshes the form.
        expect(page.get_by_label('خدمت',exact=True)).to_have_value(str(booking['serviceId']))
        url=base+f"/api/v1/workspace/customer/businesses/{booking['businessId']}/booking-availability?"+urllib.parse.urlencode({
            'date':target,'serviceId':booking['serviceId'],'slots':'true'})
        # Independently query the same authenticated server to prove it excludes
        # the reserved slot; browser service-worker timing cannot hide a backend defect.
        fresh=context.request.get(url,headers={'X-PerTime-Panel':'customer'})
        assert fresh.ok,(fresh.status,fresh.text())
        available=fresh.json()
        assert {'start':start,'end':end} not in available,('Server advertised reserved slot',booking,available)
        assert available,'Fixture should have other free slots'
        free=available[0]
        unavailable=page.locator(f'.hour-tiles button[data-start="{start}"][data-end="{end}"]')
        free_tile=page.locator(f'.hour-tiles button[data-start="{free["start"]}"][data-end="{free["end"]}"]')
        def check_reserved_and_free():
            expect(free_tile).to_be_enabled() # prove ready; not a blanket loading/busy disable
            expect(unavailable).to_contain_text('در دسترس نیست')
            expect(unavailable).to_be_disabled()
            expect(page.get_by_role('button',name='ارسال درخواست')).to_be_disabled()
        check_reserved_and_free()
        # Check another date then return through the actual calendar: no stale
        # result may re-enable the reserved slot when selecting the original date.
        other=page.get_by_role('button',name='۱ هفته بعد',exact=True)
        other.click()
        expect(other).to_have_attribute('aria-pressed','true')
        picker.locator('button.value').click()
        # Angular renders calendar cells asynchronously. Wait for the open month
        # before deciding whether the target lies in the preceding month.
        expect(picker.locator('button[data-date]').first).to_be_visible()
        day=picker.locator(f'button[data-date="{target}"]:not([disabled])')
        if not day.count():
            previous=picker.get_by_role('button',name='ماه قبل')
            expect(previous).to_be_enabled()
            previous.click()
        expect(day).to_be_visible()
        day.click()
        expect(other).to_have_attribute('aria-pressed','false')
        check_reserved_and_free()
        print('Browser booking availability requests:',observed_availability,flush=True)
        assert any(path.endswith(f"/customer/businesses/{booking['businessId']}/booking-availability") and query.get('date')==[target]
                   and query.get('serviceId')==[str(booking['serviceId'])] and query.get('slots')==['true'] and 'exclude' not in query
                   for path,query in observed_availability), observed_availability
    page.goto(base+'/#/provider/requests')
    pending=page.locator('.booking-panel article').filter(has_text='اصلاح ساده')
    expect(pending).to_be_visible(timeout=30000)
    pending.get_by_role('button',name='تأیید',exact=True).click()
    expect(pending).to_contain_text('تأیید شده')
    page.goto(base+'/#/customer/appointments')
    expect(page.locator('.booking-panel article').filter(has_text='اصلاح ساده')).to_contain_text('تأیید شده',timeout=30000)
    expect(page.locator('.booking-panel article').filter(has_text='تعویض فیلتر هوا')).to_contain_text('در انتظار تأیید')
    print('SQLite mobile browser: Friday working hours, two real bookings, provider confirmation visible in customer panel passed.')
    browser.close()
