"""Controlled browser smoke against independently compiled role apps.

Run after npm run build:panels, with local Chromium and Python Playwright.
The fixture intercepts API calls; the actual HTTPS gateway and backend
auth/tenant behavior are covered by separate CI checks.
"""
import argparse
from functools import partial
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from threading import Thread
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright, expect

parser=argparse.ArgumentParser()
parser.add_argument("--chromium",required=True)
parser.add_argument("--role",choices=("customer","provider","admin"))
args=parser.parse_args()
web=Path(__file__).resolve().parents[1]
starts=dict(customer="/customer/login",provider="/provider/onboarding",admin="/admin/login")
screens=dict(customer="/customer/appointments",provider="/provider/services",admin="/admin/users")
roles=[args.role] if args.role else list(starts)
expect.set_options(timeout=30000)
class QuietFiles(SimpleHTTPRequestHandler):
    def log_message(self,*args): pass
with sync_playwright() as pw:
    browser=pw.chromium.launch(executable_path=args.chromium,args=["--no-sandbox","--disable-dev-shm-usage","--disable-gpu","--single-process"])
    for role in roles:
        root=web/"dist"/(role+"-panel")/"browser"
        assert (root/"index.html").is_file(), root
        server=ThreadingHTTPServer(("127.0.0.1",0),partial(QuietFiles,directory=root))
        Thread(target=server.serve_forever,daemon=True).start()
        context=browser.new_context(service_workers="block",viewport={"width":390,"height":844},locale="fa-IR")
        page=context.new_page()
        requests=[]
        page_errors=[]
        page.on("pageerror",lambda e:page_errors.append(type(e).__name__))
        def fixture(route):
            path=urlparse(route.request.url).path
            requests.append((path,route.request.headers.get("x-pertime-panel")))
            if path=="/api/v1/status":
                route.fulfill(json={"ready":True,"localAcceptance":True})
            elif path=="/api/v1/identity/access-mode":
                route.fulfill(json={"testAuthentication":False,"adminPasswordEnabled":False,"independentSessions":True})
            else:
                route.fulfill(status=401,body="")
        page.route("**/api/v1/**",fixture)
        base=f"http://127.0.0.1:{server.server_port}"
        try:
            page.goto(base+"/")
            expect(page).to_have_url(base+"/#"+starts[role])
            if role!="provider":
                expect(page.get_by_role("textbox",name="شماره موبایل")).to_be_visible()
            else:
                expect(page.locator("main.landing-page")).to_be_visible()
                # Provider login must also be registered without exposing other routes.
                page.goto(base+"/#/provider/login")
                expect(page.get_by_role("textbox",name="شماره موبایل")).to_be_visible()
            assert page.locator("a.portal-card").count()==0
            for other in set(starts)-{role}:
                page.goto(base+"/#"+screens[other])
                expect(page).to_have_url(base+"/#"+starts[role])
                assert page.locator("a.portal-card").count()==0
            assert requests and all(panel==role for _,panel in requests), requests
            assert not page_errors,page_errors
            assert page.evaluate("document.documentElement.scrollWidth <= innerWidth+2")
            print(f"Compiled {role} panel: own root, fixed API role, login and cross-role fallback passed.")
        finally:
            context.close()
            server.shutdown()
    browser.close()
