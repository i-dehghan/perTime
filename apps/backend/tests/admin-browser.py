"""Optional connected local admin browser acceptance after synthetic API data is seeded."""
import argparse
from pathlib import Path
from playwright.sync_api import sync_playwright,expect
parser=argparse.ArgumentParser()
parser.add_argument('--chromium',required=True)
parser.add_argument('--output',default='/tmp/pertime-admin-browser')
args=parser.parse_args()
out=Path(args.output);out.mkdir(parents=True,exist_ok=True)
with sync_playwright() as pw:
    browser=pw.chromium.launch(executable_path=args.chromium,args=['--no-sandbox','--disable-dev-shm-usage','--disable-gpu','--single-process'])
    ctx=browser.new_context(viewport={'width':1440,'height':1000},locale='fa-IR',timezone_id='Asia/Tehran')
    page=ctx.new_page()
    errors=[];page.on('pageerror',lambda e: errors.append(str(e)))
    # Legacy local workspace fixture setup is separate from product sign-in.
    response=ctx.request.post('http://127.0.0.1:5080/api/v1/workspace/login/admin',
                              headers={'X-PerTime-Workspace':'1'},data={})
    assert response.ok
    page.goto('http://127.0.0.1:5080/#/admin')
    expect(page.locator('.metric')).to_have_count(4)
    expect(page.locator('h1')).to_have_text('داشبورد')
    page.evaluate('document.fonts.ready')
    assert page.evaluate("Array.from(document.querySelectorAll('img')).every(i=>i.complete&&i.naturalWidth>0)")
    page.screenshot(path=str(out/'desktop.png'),full_page=True)
    for route,title in [('users','مشتریان'),('businesses','کسب‌وکارها'),('categories','دسته‌بندی‌ها'),('services','خدمات'),('fields','فیلدهای اختصاصی'),('visits','مراجعات'),('bookings','نوبت‌ها'),('notifications','اعلان‌ها'),('settings','تنظیمات یادآوری')]:
        page.goto('http://127.0.0.1:5080/#/admin/'+route)
        expect(page.locator('h1')).to_have_text(title)
        expect(page.get_by_role('button',name='به‌روزرسانی')).to_be_visible()
        expect(page.locator('section.card').first).to_be_visible()
        assert page.evaluate('document.documentElement.scrollWidth <= innerWidth+1')
    page.goto('http://127.0.0.1:5080/#/admin/categories')
    expect(page.locator('form')).to_be_visible()
    page.get_by_label('نام دسته').fill('Browser acceptance category')
    page.get_by_role('button',name='ذخیره',exact=True).click()
    expect(page.get_by_text('Browser acceptance category',exact=True)).to_be_visible()
    page.reload()
    expect(page.get_by_text('Browser acceptance category',exact=True)).to_be_visible()
    page.set_viewport_size({'width':390,'height':844})
    page.goto('http://127.0.0.1:5080/#/admin')
    expect(page.locator('.metric')).to_have_count(4)
    assert page.evaluate('document.documentElement.scrollWidth <= innerWidth+1')
    page.screenshot(path=str(out/'mobile.png'),full_page=True)
    assert not errors,errors
    print('Admin desktop/mobile, all management routes, local assets and persisted category browser checks passed.')
    ctx.close();browser.close()
