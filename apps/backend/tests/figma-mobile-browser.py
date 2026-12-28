"""Compare the actual local acceptance UI against the 400px reference geometry.

Use synthetic verified accounts only. Images are evidence, not app surfaces.
"""
import argparse
import re
from datetime import datetime
from zoneinfo import ZoneInfo
from pathlib import Path
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright,expect

p=argparse.ArgumentParser()
p.add_argument('--base',required=True)
p.add_argument('--chromium',required=True)
p.add_argument('--output',required=True)
args=p.parse_args()
assert urlparse(args.base).scheme=='https' and urlparse(args.base).hostname in ('127.0.0.1','localhost')
out=Path(args.output);out.mkdir(parents=True,exist_ok=True)
expect.set_options(timeout=30000)
with sync_playwright() as pw:
    browser=pw.chromium.launch(executable_path=args.chromium,args=['--no-sandbox','--disable-dev-shm-usage','--disable-gpu','--single-process'])
    ctx=browser.new_context(ignore_https_errors=True,locale='fa-IR',timezone_id='Asia/Tehran',viewport={'width':400,'height':874})
    page=ctx.new_page()
    errors=[]
    page.on('pageerror',lambda e: errors.append(str(e)))
    def goto(route):
        page.goto(args.base+'/#/'+route)
    def login(role,phone):
        goto(role+'/login')
        expect(page.get_by_role('textbox',name='شماره موبایل')).to_be_visible()
        page.get_by_role('textbox',name='شماره موبایل').fill(phone)
        with page.expect_response(lambda r:r.url.endswith("/api/v1/identity/otp/request") and r.request.method=="POST") as otp_response:
            page.get_by_role('button',name='دریافت کد ورود').click()
        fixture_code=otp_response.value.json()["testCode"]
        expect(page.get_by_role('textbox',name='کد چهار رقمی ورود')).to_have_value(fixture_code)
        page.get_by_role('button',name='تأیید',exact=True).click()
        expect(page).to_have_url(args.base+'/#/'+role+'/home')
    def snap(name, width):
        page.evaluate('document.fonts.ready')
        page.screenshot(path=str(out/f'{name}-{width}.png'),full_page=True)
        assert page.evaluate('document.documentElement.scrollWidth <= innerWidth+2'),(name,page.evaluate("()=>[...document.querySelectorAll('body *')].filter(e=>{const b=e.getBoundingClientRect();return b.right>innerWidth+2||b.left<-2;}).slice(0,15).map(e=>[e.tagName,e.className?.baseVal??e.className,Math.round(e.getBoundingClientRect().left),Math.round(e.getBoundingClientRect().right)])"))
    for role,phone in [('customer','09000001001'),('provider','09000002001')]:
        login(role,phone)
        for width in (400,320):
            page.set_viewport_size({'width':width,'height':874})
            goto(role+'/home')
            ring=page.locator('pertime-weekly-due-ring')
            expect(ring).to_be_visible()
            # Owner's post-review customer homepage intentionally puts actual
            # recent bookings above the recurring-due ring; the provider
            # retains the original Figma first-screen hierarchy.
            if role=='customer':
                recent=page.get_by_role('region',name='نوبت‌های هفت روز اخیر')
                expect(recent).to_be_visible()
                expect(recent.get_by_role('link',name='همه نوبت‌ها')).to_be_visible()
                recent_box,ring_box=recent.bounding_box(),ring.bounding_box()
                assert recent_box['y']<105,recent_box
                assert ring_box['y']>=recent_box['y']+recent_box['height']-1,(recent_box,ring_box)
            else:
                assert ring.bounding_box()['y'] < 105, ring.bounding_box()
            assert ring.locator('.ring-art').evaluate('(img)=>img.complete && img.naturalWidth>0')
            nav=page.get_by_role('navigation',name='ناوبری اصلی')
            expect(nav.get_by_role('link')).to_have_count(4)
            expect(nav.locator('a[aria-current=page]')).to_have_count(1)
            expect(page.locator('pertime-mobile-page-header .brand')).to_be_visible()
            expect(ring.get_by_role('button',name='مشاهده موعد امروز')).to_be_visible()
            ring.get_by_role('button',name='مشاهده موعد امروز').click()
            expect(ring.get_by_role('button',name='مشاهده همه موعدها')).to_be_visible()
            ring.get_by_role('button',name='مشاهده همه موعدها').click()
            snap(role+'-home',width)
            goto(role+'/profile')
            hero=page.locator('.profile-hero')
            expect(hero).to_be_visible()
            assert hero.bounding_box()['height'] > 320
            assert hero.bounding_box()['width']==width
            menu=page.locator('.profile-links')
            logout=menu.get_by_role('button',name='خروج از حساب',exact=True)
            expect(logout).to_be_visible()
            expect(logout).to_have_css('font-size','13px')
            # Logout is the final focusable menu action, after the support link,
            # in both DOM and visible RTL layout (customer and provider).
            expect(menu.locator('a,button').last).to_have_text('خروج از حساب')
            support=menu.get_by_role('link',name='پشتیبانی پرتایم',exact=True)
            expect(support).to_be_visible()
            support_box,logout_box=support.bounding_box(),logout.bounding_box()
            assert support_box['y']+support_box['height']<=logout_box['y']+1
            # The fixed bottom navigation must not intercept the last action.
            logout.click(trial=True)
            snap(role+'-profile',width)
            goto(role+'/notifications')
            active=page.get_by_role('navigation',name='ناوبری اصلی').locator('a[aria-current=page]')
            # Unread count is part of the link text; verify selected route and label independently.
            expect(active).to_have_count(1)
            expect(active).to_have_attribute('href',f'#/{role}/notifications')
            expect(active).to_contain_text('اعلان‌ها')
            snap(role+'-notifications',width)
            if role=='customer':
                goto('customer/businesses')
                grid=page.locator('.directory-grid')
                expect(grid).to_be_visible()
                assert len(grid.evaluate('(e)=>getComputedStyle(e).gridTemplateColumns.split(" ")'))==2
                snap('customer-directory',width)
                # Select a real scoped business instead of using a design fixture.
                card=grid.locator('.business-card-copy').first
                expect(card).to_be_visible()
                card.click()
                expect(page.locator('.connected-identity')).to_be_visible()
                expect(page.get_by_role('region',name='ساعات کاری کسب‌وکار')).to_be_visible()
                snap('customer-details',width)
                page.get_by_role('link',name='رزرو نوبت',exact=True).click()
                expect(page.get_by_role('heading',name='رزرو و نوبت‌های من')).to_be_visible()
                expect(page.get_by_label('خدمت',exact=True)).to_be_visible()
                page.get_by_label('خدمت',exact=True).select_option(index=1)
                page.get_by_role('button',name='۳۰ روز بعد' if datetime.now(ZoneInfo('Asia/Tehran')).weekday()==4 else '۱ هفته بعد',exact=True).click()
                # All seeded businesses have at least one weekday interval. The
                # displayed tiles must come from the authoritative availability.
                tiles=page.locator('.hour-tiles button:not([disabled])')
                expect(tiles.first).to_be_visible()
                expect(page.get_by_role('button',name='ارسال درخواست')).to_be_disabled()
                tiles.first.click()
                expect(tiles.first).to_have_attribute('aria-pressed','true')
                expect(page.get_by_label('ساعت شروع',exact=True)).to_have_count(0)
                expect(page.get_by_label('ساعت پایان',exact=True)).to_have_count(0)
                expect(page.get_by_role('button',name='ارسال درخواست')).to_be_enabled()
                snap('customer-booking',width)
                goto('customer/appointments')
                expect(page.get_by_role('link',name='افزودن وقت جدید',exact=False)).to_be_visible()
                expect(page.locator('.booking-panel form')).to_have_count(0)
                snap('customer-appointments',width)
                for route in ['relationships','check-in','support']:
                    goto('customer/'+route)
                    if route=='support':
                        expect(page.locator('.pt-operational-page')).to_be_visible()
                    else:
                        expect(page.locator('main')).to_be_visible()
                    snap('customer-'+route,width)
            else:
                for route in ['setup','edit','category','services','schedule','clients','visit','history','requests','relationships','check-in']:
                    goto('provider/'+route+'?businessId=1')
                    expect(page.locator('main')).to_be_visible()
                    if route in ['setup','edit']:
                        avatar=page.get_by_role('button',name='مدیریت تصویر کسب‌وکار')
                        expect(avatar).to_be_enabled()
                        expect(avatar).to_be_visible()
                        expect(avatar).to_have_css('width','112px')
                        expect(avatar).to_have_css('height','112px')
                        bounds=avatar.bounding_box()
                        assert bounds and abs(bounds['width']-bounds['height'])<=1
                        expect(page.locator('pertime-iran-map input')).to_have_count(0)
                        expect(page.get_by_label('انتخاب تصویر کسب‌وکار')).not_to_be_visible()
                    if route=='schedule':
                        day=page.get_by_role('button',name='ویرایش شنبه',exact=True)
                        expect(day).to_be_visible()
                        expect(day).to_have_attribute('aria-expanded','false')
                        day.click()
                        expect(day).to_have_attribute('aria-expanded','true')
                        page.get_by_role('button',name='تأیید و بستن').click()
                        expect(day).to_have_attribute('aria-expanded','false')
                    elif route=='category':
                        expect(page.locator('.provider-category-picker')).to_be_visible()
                    elif route=='services':
                        expect(page.get_by_label('نام خدمت',exact=True)).to_be_visible()
                    elif route=='visit':
                        expect(page.get_by_label('انتخاب مشتری')).to_be_visible()
                    snap('provider-'+route,width)
                for route in ['wallet','subscriptions','support']:
                    goto('provider/'+route)
                    expect(page.locator('.pt-operational-page')).to_be_visible()
                    snap('provider-'+route,width)
    assert not errors,errors
    browser.close()
print('Original 400px mobile dashboard, profile, directory, details, provider forms, category, hours, notifications and booking geometry verified at 400px and 320px with actual SQLite source host.')
