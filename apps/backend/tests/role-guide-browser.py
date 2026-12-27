"""Verify the role-specific guide for newly created local accounts without businesses."""
import argparse
import pathlib
import re
import urllib.parse
from playwright.sync_api import sync_playwright,expect

parser=argparse.ArgumentParser()
parser.add_argument('--base',required=True)
parser.add_argument('--chromium',required=True)
parser.add_argument('--output')
args=parser.parse_args()
base=args.base.rstrip('/')
address=urllib.parse.urlsplit(base)
assert address.scheme=='https' and address.hostname in ('localhost','127.0.0.1')
expect.set_options(timeout=30000)
with sync_playwright() as pw:
    browser=pw.chromium.launch(executable_path=args.chromium,args=['--no-sandbox','--disable-dev-shm-usage','--disable-gpu','--single-process'])
    ctx=browser.new_context(ignore_https_errors=True,locale='fa-IR',timezone_id='Asia/Tehran',viewport={'width':390,'height':844})
    page=ctx.new_page()
    errors=[]
    page.on('pageerror',lambda e: errors.append(str(e)))
    def enter(role,mobile):
        page.goto(base+f'/#/{role}/login')
        page.get_by_role('textbox',name='شماره موبایل').fill(mobile)
        with page.expect_response(lambda r:r.url.endswith("/api/v1/identity/otp/request") and r.request.method=="POST") as otp_response:
            page.get_by_role('button',name='دریافت کد ورود').click()
        fixture_code=otp_response.value.json()["testCode"]
        expect(page.get_by_role('textbox',name='کد چهار رقمی ورود')).to_have_value(fixture_code)
        page.get_by_role('button',name='تأیید',exact=True).click()
        expect(page).to_have_url(base+f'/#/{role}/home')
    def image(name):
        if args.output:
            output=pathlib.Path(args.output)
            output.mkdir(parents=True,exist_ok=True)
            page.screenshot(path=str(output/name),full_page=True)

    # Synthetic verified accounts are created by local authentication. No real data,
    # account identifiers or private user details appear in this test.
    page.goto(base+'/#/provider')
    expect(page).to_have_url(base+'/#/provider/onboarding')
    expect(page.locator('.intro-v2')).to_be_visible()
    expect(page.locator('.dots button[aria-pressed=true]')).to_have_count(1)
    dots=page.locator('.dots button span')
    expect(dots).to_have_count(3)
    for dot in dots.all():
        box=dot.bounding_box()
        assert box and abs(box['width']-box['height'])<0.5 and box['width']<=12
    page.get_by_role('button',name='مرحله 2',exact=True).click()
    expect(page.get_by_role('button',name='مرحله 2',exact=True)).to_have_attribute('aria-pressed','true')
    page.get_by_role('button',name='مرحله بعد').click()
    expect(page.get_by_role('button',name='مرحله 3',exact=True)).to_have_attribute('aria-pressed','true')
    page.get_by_role('link',name='شروع',exact=True).click()
    expect(page).to_have_url(base+'/#/provider/login')
    enter('provider','09000007981')
    guide=page.locator('pertime-role-guide')
    expect(page.get_by_text('کسب‌وکاری ثبت نشده است.',exact=True)).to_be_visible()
    expect(guide.get_by_role('heading',name='اطلاعات کسب‌وکار را ثبت کنید')).to_be_visible()
    expect(guide.get_by_role('progressbar')).to_have_attribute('aria-valuenow','17')
    assert page.evaluate('document.documentElement.scrollWidth <= innerWidth+2')
    image('new-provider-guide.png')
    guide.get_by_role('link',name='باز کردن فرم اطلاعات').click()
    expect(page).to_have_url(base+'/#/provider/setup')
    expect(page.get_by_label('نام کسب‌وکار')).to_be_visible()
    page.goto(base+'/#/provider/home')
    expect(guide.get_by_role('button',name='راهنمای شروع',exact=True)).to_be_visible()
    guide.get_by_role('button',name='راهنمای شروع',exact=True).click()
    expect(guide.get_by_role('heading',name='اطلاعات کسب‌وکار را ثبت کنید')).to_be_visible()
    for _ in range(5):guide.get_by_role('button',name='بعدی',exact=True).click()
    expect(guide.get_by_role('heading',name='نوبت‌ها و پذیرش مشتری را مدیریت کنید')).to_be_visible()
    expect(guide.get_by_role('progressbar')).to_have_attribute('aria-valuenow','100')
    guide.get_by_role('button',name='پایان راهنما').click()
    page.reload()
    expect(guide.get_by_role('button',name='راهنمای شروع',exact=True)).to_be_visible()
    assert page.evaluate("Object.keys(localStorage).some(k => k.startsWith('pertime.guide.v2.provider.') && localStorage.getItem(k)==='seen')")

    enter('customer','09000007982')
    expect(guide.get_by_role('heading',name='درخواست عضویت را بررسی کنید')).to_be_visible(timeout=30000)
    expect(page.locator('.connected .stats')).to_be_visible(timeout=30000)
    image('new-customer-guide.png')
    guide.get_by_role('link',name='مشاهده درخواست‌های ارتباط').click()
    expect(page).to_have_url(base+'/#/customer/relationships')
    expect(page.get_by_text('درخواست ارتباطی ثبت نشده است.',exact=True)).to_be_visible()
    page.goto(base+'/#/customer/home')
    expect(guide.get_by_role('button',name='راهنمای شروع',exact=True)).to_be_visible()
    page.reload()
    expect(guide.get_by_role('button',name='راهنمای شروع',exact=True)).to_be_visible()
    guide.get_by_role('button',name='راهنمای شروع',exact=True).click()
    expect(guide.get_by_role('heading',name='درخواست عضویت را بررسی کنید')).to_be_visible()
    page.set_viewport_size({'width':320,'height':700})
    assert page.evaluate('document.documentElement.scrollWidth <= innerWidth+2')
    guide.get_by_role('button',name='بستن راهنما').click()
    assert page.evaluate("Object.keys(localStorage).some(k => k.startsWith('pertime.guide.v2.customer.') && localStorage.getItem(k)==='seen')")
    # Guide interaction creates no businesses, customer relationships or bookings.
    assert page.evaluate("""async()=>await (await fetch('/api/v1/workspace/customer/relationships',{headers:{'X-PerTime-Panel':'customer'}})).json()""")==[]
    page.goto(base+'/#/provider/home')
    expect(page.get_by_text('کسب‌وکاری ثبت نشده است.',exact=True)).to_be_visible()
    expect(guide.get_by_role('button',name='راهنمای شروع',exact=True)).to_be_visible()
    # A full sign-out and sign-in of the same provider retains the first impression.
    page.goto(base+'/#/provider/profile')
    page.get_by_role('button',name='خروج از حساب').click()
    expect(page).to_have_url(base+'/#/provider/login')
    enter('provider','09000007981')
    expect(guide.get_by_role('button',name='راهنمای شروع',exact=True)).to_be_visible()
    page.goto(base+'/#/provider/profile')
    page.get_by_role('button',name='خروج از حساب').click()
    expect(page).to_have_url(base+'/#/provider/login')
    # A different verified account in the same browser gets its own first impression.
    enter('provider','09000007983')
    expect(guide.get_by_role('heading',name='اطلاعات کسب‌وکار را ثبت کنید')).to_be_visible()
    # Leaving/reloading before pressing Finish must not automatically reopen.
    page.reload()
    expect(guide.get_by_role('button',name='راهنمای شروع',exact=True)).to_be_visible()
    assert not errors,errors
    browser.close()
print('Role guide browser: new provider with no business, real setup link, independent role preferences, customer approval link, dismiss/reopen and RTL 320px passed.')
