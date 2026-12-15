"""Optional production browser acceptance runner; requires Python Playwright and Chromium.
Run from anywhere. Uses only synthetic previews and a temporary loopback HTTP server.
"""
import argparse
import functools
import http.server
import json
from pathlib import Path
import re
import threading
import tempfile
from playwright.sync_api import sync_playwright, expect

WEB = Path(__file__).resolve().parents[1]

def routes_from(source):
    paths = re.findall(r"\bpath:\s*'([^']*)'", source)
    return sorted({p for p in paths if p != '**'} | {r+s for r in ('customer','provider') for s in ('','/login','/code')})


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--chromium', help='Optional installed Chromium executable')
    parser.add_argument('--output', type=Path, default=Path(tempfile.gettempdir())/'pertime-browser-audit')
    args = parser.parse_args()
    root = WEB/'dist/admin/browser'
    for name in ('index.html','ngsw.json','ngsw-worker.js','manifest.webmanifest'):
        if not (root/name).is_file(): raise SystemExit(f'Production build missing {name}; run npm run build first')
    args.output.mkdir(parents=True, exist_ok=True)
    routes = routes_from((WEB/'src/main.ts').read_text())
    server = http.server.ThreadingHTTPServer(('127.0.0.1',0),functools.partial(http.server.SimpleHTTPRequestHandler,directory=str(root)))
    threading.Thread(target=server.serve_forever,daemon=True).start()
    url=f'http://127.0.0.1:{server.server_port}/#/'
    report=[]
    def run(name, fn):
        try: fn(); report.append({'check':name,'passed':True})
        except Exception as e: report.append({'check':name,'passed':False,'error':str(e)})
    try:
        with sync_playwright() as pw:
            browser=pw.chromium.launch(**({'executable_path':args.chromium} if args.chromium else {}))
            for width,height in [(320,740),(400,874),(1280,900)]:
                ctx=browser.new_context(viewport={'width':width,'height':height},locale='fa-IR',timezone_id='Asia/Tehran')
                page=ctx.new_page(); page.set_default_timeout(10000); errors=[]
                page.on('pageerror',lambda e: errors.append(str(e)))
                def route_check(route):
                    errors.clear()
                    page.goto(url+route,wait_until='domcontentloaded')
                    page.reload(wait_until='domcontentloaded')
                    page.locator('main').wait_for(state='visible')
                    page.evaluate('document.fonts.ready')
                    page.wait_for_timeout(150)
                    assert page.evaluate('document.documentElement.dir')=='rtl','Root direction is not RTL'
                    assert page.evaluate('document.documentElement.scrollWidth <= innerWidth + 1'),'Horizontal overflow'
                    assert page.evaluate('location.hash')=='#/'+route,'Unexpected route redirect'
                    assert not errors,errors
                    page.screenshot(path=str(args.output/f'{width}-{route.replace("/","-") or "root"}.png'))
                for route in routes: run(f'{width}px /{route}',lambda r=route:route_check(r))
                ctx.close()
            ctx=browser.new_context(viewport={'width':400,'height':874},locale='fa-IR',timezone_id='Asia/Tehran')
            page=ctx.new_page(); page.set_default_timeout(10000)
            def dialog():
                page.goto(url+'admin-preview/categories');trigger=page.get_by_role('button',name='افزودن نمونه');trigger.click()
                panel=page.locator('dialog[open]');panel.wait_for();assert panel.evaluate('(el)=>el.matches(":modal")')
                page.keyboard.press('Escape');panel.wait_for(state='hidden');assert trigger.evaluate('(el)=>el===document.activeElement'),'Focus not restored'
            run('admin modal Escape and focus',dialog)
            def sheet():
                page.goto(url+'customer/appointments');page.locator('.visit-list .visit-row').first.click();page.get_by_role('button',name='لغو وقت',exact=True).click();panel=page.locator('dialog[open].sheet');panel.wait_for();page.get_by_role('button',name='انصراف',exact=True).click();panel.wait_for(state='hidden')
            run('customer cancellation sheet',sheet)
            def calendar():
                page.goto(url+'customer/booking')
                picker = page.locator('pertime-jalali-picker')
                picker.wait_for()

                heading = picker.locator('.head strong')
                title = heading.inner_text()
                picker.get_by_role('button', name='ماه بعد').click()

                expect(heading).not_to_have_text(title, timeout=5000)

                day = picker.locator('.grid button:not([disabled])').first
                expect(day).to_be_enabled()
                day.click()

                slot = page.get_by_role('button', name='09:00', exact=True)
                expect(slot).to_be_visible()
                slot.click()

                submit = page.get_by_role(
                    'button', name='ثبت وقت آزمایشی', exact=True
                )
                expect(submit).to_be_enabled(timeout=5000)

            run('Jalali calendar and booking selection',calendar)
            def directory():
                page.goto(url+'customer/businesses')
                expect(page.locator('.business-card')).to_have_count(6)
                page.get_by_role('button',name='آرایشی و بهداشتی',exact=True).click()
                expect(page.locator('.business-card')).to_have_count(3)
                page.get_by_role('searchbox',name='جستجوی کسب‌وکارها').fill('سالن نمونه آرا')
                expect(page.locator('.business-card')).to_have_count(1)
                page.get_by_role('button',name='پاک کردن جستجو').click()
                a=page.locator('.business-card[data-business-id="beauty-1"] .bookmark')
                b=page.locator('.business-card[data-business-id="beauty-2"] .bookmark')
                a.click();expect(a).to_have_attribute('aria-pressed','true');expect(b).to_have_attribute('aria-pressed','false')
                page.get_by_role('link',name='پروفایل',exact=True).click()
                page.get_by_role('link',name='کسب‌وکارهای نشان شده',exact=True).click()
                expect(page.locator('.business-card')).to_have_count(1)
                expect(page.locator('.business-card')).to_have_attribute('data-business-id','beauty-1')
                page.locator('.business-card-link').click()
                expect(page.locator('.identity-name h2')).to_have_text('سالن نمونه آرا')
                expect(page.get_by_role('button',name='نشان کردن سالن نمونه آرا')).to_have_attribute('aria-pressed','true')
                page.get_by_role('button',name=re.compile('ساعات کاری')).click()
                expect(page.locator('.hours-line')).to_have_count(7)
                page.locator('.business-map').scroll_into_view_if_needed()
                page.wait_for_function("document.querySelector('.business-map img')?.naturalWidth > 0")
                page.get_by_role('link',name='بازگشت',exact=True).click()
                expect(page.locator('.business-card')).to_have_count(1)
                page.locator('.business-card .bookmark').click()
                expect(page.locator('.business-card')).to_have_count(0)
            run('business search, category filter, independent bookmarks, detail hours and map',directory)
            def scoped_booking():
                page.goto(url+'customer/businesses')
                page.locator('.business-card[data-business-id="beauty-2"] .business-card-link').click()
                expect(page.locator('.identity-name h2')).to_have_text('سالن نمونه سپید')
                page.get_by_role('button',name='وقت‌های من',exact=True).click()
                expect(page.locator('.visit-list .visit-row')).to_have_count(1)
                before=page.locator('.visit-list .visit-row').count()
                page.get_by_role('link',name='+ افزودن وقت جدید',exact=True).click()
                expect(page.locator('.booking-context h2')).to_have_text('سالن نمونه سپید')
                picker=page.locator('pertime-jalali-picker');picker.wait_for()
                heading=picker.locator('.head strong');title=heading.inner_text()
                picker.get_by_role('button',name='ماه بعد').click();expect(heading).not_to_have_text(title)
                picker.locator('.grid button:not([disabled])').first.click()
                page.get_by_role('button',name='09:00',exact=True).click()
                submit=page.get_by_role('button',name='ثبت وقت آزمایشی',exact=True);expect(submit).to_be_enabled();submit.click()
                expect(page.get_by_text('وقت آزمایشی ثبت شد؛ رزرو واقعی انجام نشده است.',exact=True)).to_be_visible()
                page.get_by_role('link',name='بازگشت به وقت‌های من',exact=True).click()
                expect(page.locator('.visit-list .visit-row')).to_have_count(before+1)
                page.get_by_role('link',name='خانه',exact=True).click()
                expect(page.locator('.visit[data-business-id="beauty-2"]')).to_have_count(before+1)
                page.locator('.visit[data-visit-id="1"] .visit-more').click()
                panel=page.locator('dialog[open].sheet');expect(panel).to_be_visible()
                panel.get_by_role('link',name='لغو وقت',exact=True).click()
                expect(page.get_by_role('dialog',name='تأیید لغو وقت')).to_be_visible()
                page.get_by_role('button',name='انصراف',exact=True).click()
                expect(page.get_by_role('dialog',name='تأیید لغو وقت')).not_to_be_visible()
            run('business-scoped booking and dashboard appointment actions',scoped_booking)
            def scoped_review():
                page.goto(url+'customer/businesses')
                page.locator('.business-card[data-business-id="beauty-1"] .business-card-link').click()
                page.get_by_role('button',name='نظرات',exact=True).click()
                page.get_by_role('button',name='امتیاز 5',exact=True).click()
                page.get_by_role('textbox',name='متن نظر').fill('نظر آزمایشی مخصوص آرا')
                page.get_by_role('button',name='ثبت نظر آزمایشی',exact=True).click()
                expect(page.get_by_text('نظر آزمایشی مخصوص آرا',exact=True)).to_be_visible()
                page.get_by_role('link',name='بازگشت',exact=True).click()
                page.locator('.business-card[data-business-id="beauty-2"] .business-card-link').click()
                page.get_by_role('button',name='نظرات',exact=True).click()
                expect(page.get_by_text('نظر آزمایشی مخصوص آرا',exact=True)).to_have_count(0)
            run('business-scoped review isolation',scoped_review)
            def unread_badge():
                page.goto(url+'customer/home')
                expect(page.locator('.mail .unread-dot')).to_be_visible()
                page.get_by_role('link',name='پیام‌های خوانده‌نشده نمونه',exact=True).click()
                entry=page.locator('.entry').filter(has_text='مخاطب نمونه ۱')
                expect(entry.get_by_text('پیام نمونه خوانده‌نشده')).to_be_visible()
                entry.get_by_role('link',name='باز کردن گفتگو').click()
                expect(page.get_by_text('سلام، این یک پیام دریافتی آزمایشی است.',exact=True)).to_be_visible()
                page.get_by_role('link',name='خانه',exact=True).click()
                expect(page.locator('.mail .unread-dot')).to_have_count(0)
            run('customer unread badge clears when preview conversation opens',unread_badge)
            def offline():
                page.goto(url+'customer/home');page.locator('main.home').wait_for();page.wait_for_function('navigator.serviceWorker.getRegistration().then(r=>!!r?.active)',timeout=45000);page.reload();page.wait_for_function('!!navigator.serviceWorker.controller',timeout=45000);ctx.set_offline(True)
                try: page.reload(wait_until='domcontentloaded');page.locator('main.home').wait_for();assert page.evaluate('!!navigator.serviceWorker.controller')
                finally:ctx.set_offline(False)
            run('service worker controlled offline reload',offline)
            ctx.close();browser.close()
    finally: server.shutdown();server.server_close()
    (args.output/'report.json').write_text(json.dumps(report,ensure_ascii=False,indent=2))
    failed=sum(not x['passed'] for x in report)
    print(f'{len(report)-failed}/{len(report)} passed; report: {args.output / "report.json"}')
    raise SystemExit(bool(failed))

if __name__=='__main__':main()
