"""Actual loopback SQLite acceptance, with controlled failure on inbox read only."""
import argparse, os, re
from pathlib import Path
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright, expect, TimeoutError as PlaywrightTimeout
parser=argparse.ArgumentParser()
parser.add_argument('--base',required=True)
parser.add_argument('--chromium',required=True)
parser.add_argument('--output',required=True,type=Path)
parser.add_argument('--skip-admin',action='store_true',help='Use only customer/provider OTP; CI admin interaction is exercised by native PostgreSQL browser.')
args=parser.parse_args()
assert urlparse(args.base).scheme=='https' and urlparse(args.base).hostname in ('127.0.0.1','localhost')
args.output.mkdir(parents=True,exist_ok=True)
expect.set_options(timeout=30000)
with sync_playwright() as pw:
    browser=pw.chromium.launch(executable_path=args.chromium,args=['--no-sandbox','--disable-dev-shm-usage','--disable-gpu','--single-process'])
    ctx=browser.new_context(ignore_https_errors=True,service_workers='block',locale='fa-IR',timezone_id='Asia/Tehran',viewport={'width':1280,'height':900})
    page=ctx.new_page()
    errors=[];page.on('pageerror',lambda e:errors.append(str(e)))
    if not args.skip_admin:
        page.goto(args.base+'/#/admin/login')
        try:
            page.get_by_label('نام کاربری').fill(os.environ['PERTIME_TEST_ADMIN_USERNAME'])
            page.get_by_label('رمز عبور').fill(os.environ['PERTIME_TEST_ADMIN_PASSWORD'])
            page.get_by_role('button',name='ورود',exact=True).click()
            expect(page).to_have_url(args.base+'/#/admin')
        except Exception:
            raise RuntimeError('Local administrator authentication failed') from None
        for width in (1280,390,320):
            page.set_viewport_size({'width':width,'height':900 if width==1280 else 844})
            page.goto(args.base+'/#/admin')
            expect(page.locator('.metric')).to_have_count(4)
            nav=page.get_by_role('navigation',name='منوی مدیریت')
            menu=page.get_by_role('button',name='منو',exact=True)
            search=page.get_by_role('searchbox',name='جستجوی منو')
            if width<761:
                menu.click();expect(search).to_be_focused()
            expect(nav.get_by_role('link')).to_have_count(14)
            search.fill('كسب و كارها')
            expect(nav.get_by_role('link')).to_have_text('کسب‌وکارها')
            expect(page.locator('#nav-match-count')).to_have_text('۱ نتیجه در منو')
            page.screenshot(path=str(args.output/f'admin-search-{width}.png'),full_page=False)
            search.press('Enter')
            expect(nav.get_by_role('link')).to_be_focused()
            search.fill('مدیریت کسب و کار')
            expect(nav.get_by_role('link')).to_have_count(5)
            page.get_by_role('button',name='پاک کردن جستجوی منو').click()
            expect(search).to_be_focused();expect(nav.get_by_role('link')).to_have_count(14)
            search.fill('no-matches')
            expect(page.get_by_text('منویی مطابق جستجو یافت نشد.')).to_be_visible()
            search.press('Escape')
            if width<761:
                expect(nav).to_be_hidden();expect(menu).to_be_focused()
                menu.click();expect(search).to_have_value('');menu.click()
            else:
                expect(search).to_be_focused();expect(nav.get_by_role('link')).to_have_count(14)
            assert page.evaluate('document.documentElement.scrollWidth <= innerWidth+1')
            page.screenshot(path=str(args.output/f'admin-{width}.png'),full_page=True)
    for role,phone in [('customer','09000001973'),('provider','09000002001')]:
        page.goto(args.base+'/#/'+role+'/login')
        page.get_by_role('textbox',name='شماره موبایل').fill(phone)
        with page.expect_response(lambda r:r.url.endswith('/api/v1/identity/otp/request') and r.request.method=='POST') as res:
            page.get_by_role('button',name='دریافت کد ورود').click()
        field=page.get_by_role('textbox',name='کد چهار رقمی ورود')
        expect(field).to_be_visible()
        page.wait_for_function('([el, code]) => el.value === code',arg=[field.element_handle(),res.value.json()['testCode']])
        page.get_by_role('button',name='تأیید',exact=True).click()
        expect(page).to_have_url(args.base+'/#/'+role+'/home')
        for width in (390,320):
            page.set_viewport_size({'width':width,'height':844})
            page.goto(args.base+'/#/'+role+'/notifications')
            expect(page.locator('.notice-controls')).to_be_visible()
            assert page.evaluate('document.documentElement.scrollWidth <= innerWidth+1')
            page.screenshot(path=str(args.output/f'{role}-{width}.png'),full_page=True)
        # Controlled failure is test-only; the next retry hits the real server.
        page.route('**/api/v1/status',lambda r:r.fulfill(status=503,content_type='application/json',body='{}'))
        page.reload()
        expect(page.get_by_role('button',name='تلاش مجدد')).to_be_visible()
        page.unroute('**/api/v1/status')
        # An authorized realtime sync may recover just after the fault is
        # released. Accept the actual recovered inbox in that case, rather
        # than waiting for a retry button that intentionally disappeared.
        try:
            page.get_by_role('button',name='تلاش مجدد').click(timeout=3000)
        except PlaywrightTimeout:
            expect(page.locator('.notice-controls')).to_be_visible(timeout=15000)
        expect(page.locator('.notice-controls')).to_be_visible()
        expect(page.get_by_role('button',name='تلاش مجدد')).to_have_count(0)
    assert not errors,errors
    browser.close()
print('Stage63 actual HTTPS SQLite customer/provider at 320/390 and '+('admin covered separately by PostgreSQL.' if args.skip_admin else 'admin at 320/390/1280 passed.'))
