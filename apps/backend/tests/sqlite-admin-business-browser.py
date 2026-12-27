"""Actual RTL admin/category/business and owner service management UI, isolated SQLite only."""
import argparse,os,re,uuid
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright,expect
parser=argparse.ArgumentParser()
parser.add_argument('--base',required=True)
parser.add_argument('--chromium',required=True)
args=parser.parse_args()
assert urlparse(args.base).scheme=='https' and urlparse(args.base).hostname in ('127.0.0.1','localhost')
username=os.environ.get('PERTIME_TEST_ADMIN_USERNAME')
password=os.environ.get('PERTIME_TEST_ADMIN_PASSWORD')
if not username or not password:
    print('SQLite admin business browser skipped: optional private local administrator credentials absent.')
    raise SystemExit(0)
expect.set_options(timeout=30000)
suffix=uuid.uuid4().hex[:6]
category='سوپرمارکت '+suffix
business='فروشگاه آزمایشی '+suffix
service='خرید هفتگی '+suffix
with sync_playwright() as pw:
    browser=pw.chromium.launch(executable_path=args.chromium,args=['--no-sandbox','--disable-dev-shm-usage','--disable-gpu','--single-process'])
    ctx=browser.new_context(ignore_https_errors=True,viewport={'width':390,'height':844},locale='fa-IR',timezone_id='Asia/Tehran')
    page=ctx.new_page()
    page.goto(args.base+'/#/provider/login')
    page.get_by_role('textbox',name='شماره موبایل').fill('09000001946')
    with page.expect_response(lambda r:r.url.endswith("/api/v1/identity/otp/request") and r.request.method=="POST") as otp_response:
        page.get_by_role('button',name='دریافت کد ورود').click()
    fixture_code=otp_response.value.json()["testCode"]
    expect(page.get_by_role('textbox',name='کد چهار رقمی ورود')).to_have_value(fixture_code)
    page.get_by_role('button',name='تأیید',exact=True).click()
    expect(page).to_have_url(args.base+'/#/provider/home')
    page.goto(args.base+'/#/admin/login')
    # Never print optional credential values or locator failures containing user-entered values.
    try:
        page.get_by_label('نام کاربری').fill(username)
        page.get_by_label('رمز عبور').fill(password)
        page.get_by_role('button',name='ورود',exact=True).click()
        expect(page).to_have_url(args.base+'/#/admin')
    except Exception:
        raise RuntimeError('Private local administrator sign-in was not confirmed') from None
    page.goto(args.base+'/#/admin/financial-report')
    expect(page.get_by_text('گزارش مالی و پیامک به PostgreSQL نیاز دارد؛ در SQLite مبلغ یا آمار تخمینی نمایش داده نمی‌شود.',exact=True)).to_be_visible()
    expect(page.get_by_role('button',name='خروجی CSV خلاصه')).to_have_count(0)
    assert page.evaluate('document.documentElement.scrollWidth <= innerWidth+2')
    page.goto(args.base+'/#/admin/categories')
    page.get_by_label('نام دسته').fill(category)
    page.get_by_role('button',name='ذخیره',exact=True).click()
    row=page.locator('tbody tr').filter(has_text=category)
    expect(row).to_be_visible()
    row.get_by_role('link',name='فیلدهای اختصاصی').click()
    expect(page).to_have_url(re.compile(r'/#/admin/fields\?categoryId=\d+$'))
    selected=page.get_by_label('دسته‌بندی').locator('option:checked')
    expect(selected).to_have_text(category)
    page.get_by_label('عنوان',exact=True).fill('نوع خرید')
    page.get_by_label('الزامی').check()
    page.get_by_role('button',name='ذخیره',exact=True).click()
    expect(page.locator('tbody tr').filter(has_text='نوع خرید').filter(has_text=category)).to_be_visible()
    page.goto(args.base+'/#/admin/businesses')
    expect(page.get_by_role('heading',name='ثبت کسب‌وکار جدید')).to_be_visible()
    page.get_by_label('نام کسب‌وکار',exact=True).fill(business)
    page.get_by_label('دسته‌بندی').select_option(label=category)
    page.get_by_label('شماره موبایل خدمات‌دهنده').fill('09000001946')
    page.get_by_label('استان',exact=True).fill('تهران')
    page.get_by_label('شهر',exact=True).fill('تهران')
    page.get_by_label('نشانی',exact=True).fill('نشانی آزمایشی')
    page.get_by_role('button',name='ذخیره',exact=True).click()
    row=page.locator('tbody tr').filter(has_text=business)
    expect(row).to_contain_text(category)
    expect(row.locator('.badge')).to_have_text('ثبت شده')
    expect(row).to_contain_text('••••1946')
    edit=row.get_by_role('button',name='ویرایش',exact=True)
    expect(edit).to_have_attribute('data-pt-action','edit')
    assert edit.evaluate('el=>getComputedStyle(el).backgroundColor')=='rgb(23, 54, 91)'
    edit.click()
    revised=business+' ویرایش'
    page.get_by_label('نام کسب‌وکار',exact=True).fill(revised)
    page.get_by_role('button',name='ذخیره',exact=True).click()
    expect(page.locator('tbody tr').filter(has_text=revised)).to_be_visible()
    assert page.evaluate('document.documentElement.scrollWidth <= innerWidth+2')
    page.goto(args.base+'/#/provider/services')
    expect(page.get_by_label('نام خدمت',exact=True)).to_be_visible()
    page.get_by_label('نام خدمت',exact=True).fill(service)
    page.get_by_label('تناوب (روز)',exact=True).fill('7')
    page.get_by_role('button',name='ثبت خدمت',exact=True).click()
    offered=page.locator('article.service-management').filter(has_text=service)
    expect(offered).to_be_visible()
    offered.get_by_role('button',name='غیرفعال‌سازی').click()
    expect(offered.get_by_role('button',name='فعال‌سازی',exact=True)).to_be_visible()
    offered.get_by_role('button',name='فعال‌سازی',exact=True).click()
    expect(offered.get_by_role('button',name='غیرفعال‌سازی')).to_be_visible()
    page.goto(args.base+'/#/admin/businesses')
    expect(page.locator('tbody tr').filter(has_text=revised).locator('td').nth(5)).to_have_text('۱')
    browser.close()
print('SQLite mobile UI: category→field, admin business create/edit, registered status, masked owner, provider service add/deactivate/reactivate passed.')
