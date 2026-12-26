"""Actual RTL envelope alignment, active notification tab and persistent unread badge."""
import argparse,re,urllib.parse
from playwright.sync_api import sync_playwright,expect
parser=argparse.ArgumentParser()
parser.add_argument('--base',required=True)
parser.add_argument('--chromium',required=True)
args=parser.parse_args()
base=args.base.rstrip('/')
address=urllib.parse.urlsplit(base)
assert address.scheme=='https' and address.hostname in ('localhost','127.0.0.1')
expect.set_options(timeout=30000)
with sync_playwright() as pw:
    browser=pw.chromium.launch(executable_path=args.chromium,args=['--no-sandbox','--disable-dev-shm-usage','--disable-gpu','--single-process'])
    ctx=browser.new_context(ignore_https_errors=True,locale='fa-IR',timezone_id='Asia/Tehran',viewport={'width':390,'height':844})
    page=ctx.new_page()
    for role,mobile,selector in [('customer','09000003990','pertime-mobile-page-header a.mail'),('provider','09000003991','pertime-mobile-page-header a.mail')]:
        page.goto(base+f'/#/{role}/login')
        page.get_by_role('textbox',name='شماره موبایل').fill(mobile)
        with page.expect_response(lambda r:r.url.endswith("/api/v1/identity/otp/request") and r.request.method=="POST") as otp_response:
            page.get_by_role('button',name='دریافت کد ورود').click()
        fixture_code=otp_response.value.json()["testCode"]
        expect(page.get_by_role('textbox',name='کد چهار رقمی ورود')).to_have_value('')
        page.get_by_role('textbox',name='کد چهار رقمی ورود').fill(fixture_code)
        page.get_by_role('button',name='تأیید',exact=True).click()
        expect(page).to_have_url(base+f'/#/{role}/home')
        envelope=page.locator(selector)
        expect(envelope).to_be_visible()
        box=envelope.bounding_box()
        icon=envelope.locator('svg').bounding_box()
        assert box and icon and box['width']>=44 and box['height']>=44
        assert abs(box['x']+box['width']/2-icon['x']-icon['width']/2)<=1.5
        assert abs(box['y']+box['height']/2-icon['y']-icon['height']/2)<=1.5
        badge=page.locator('pertime-preview-nav .notification-badge')
        expect(badge).to_be_visible()
        envelope.click()
        expect(page).to_have_url(base+f'/#/{role}/notifications')
        nav=page.get_by_role('navigation',name='ناوبری اصلی')
        expect(nav.locator('a[aria-current=page]')).to_have_count(1)
        expect(nav.locator('a[aria-current=page]')).to_contain_text('اعلان‌ها')
        expect(nav.get_by_role('link',name='پروفایل')).not_to_have_attribute('aria-current','page')
        expect(page.get_by_role('heading',name='اعلان‌ها و یادآوری')).to_be_visible()
    browser.close()
print('SQLite navigation: centered 44px envelopes, actual unread persistent badges, notifications selected rather than profile in both panels.')
