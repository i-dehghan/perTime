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
from playwright.sync_api import sync_playwright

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
                from playwright.sync_api import expect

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
