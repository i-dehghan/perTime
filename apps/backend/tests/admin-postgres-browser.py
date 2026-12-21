"""Production-shaped admin read acceptance. Use only a disposable synthetic PostgreSQL
database and a temporary synthetic admin session token; never test with a real account."""
import argparse
import os
from pathlib import Path
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright, expect

parser=argparse.ArgumentParser()
parser.add_argument("--chromium",required=True)
parser.add_argument("--base",default="https://127.0.0.1:5081")
parser.add_argument("--output",default="/tmp/pertime-postgres-admin")
args=parser.parse_args()
address=urlparse(args.base)
if address.scheme!="https" or address.hostname not in ("127.0.0.1","localhost"):
    raise SystemExit("Require loopback HTTPS synthetic host.")
token=os.environ["PERTIME_TEST_TOKEN"]
out=Path(args.output);out.mkdir(parents=True,exist_ok=True)
with sync_playwright() as pw:
    browser=pw.chromium.launch(executable_path=args.chromium,args=["--no-sandbox","--disable-dev-shm-usage","--disable-gpu","--single-process"])
    context=browser.new_context(ignore_https_errors=True,viewport={"width":1440,"height":900},locale="fa-IR",timezone_id="Asia/Tehran")
    context.add_cookies([{"name":"__Host-pertime-session","value":token,"url":args.base,"secure":True,"httpOnly":True,"sameSite":"Strict"}])
    page=context.new_page()
    errors=[];page.on("pageerror",lambda e: errors.append(str(e)))
    for width,height in [(1440,900),(390,844)]:
        page.set_viewport_size({"width":width,"height":height})
        page.goto(args.base+"/#/admin")
        expect(page.locator(".metric")).to_have_count(4,timeout=15000)
        expect(page.locator("h1")).to_have_text("داشبورد")
        page.evaluate("document.fonts.ready")
        assert page.evaluate("document.documentElement.scrollWidth <= window.innerWidth + 2")
        page.screenshot(path=str(out/f"admin-{width}.png"),full_page=True)
        page.goto(args.base+"/#/admin/users")
        expect(page.get_by_text("Synthetic account",exact=True)).to_be_visible(timeout=10000)
        assert "••••" in page.locator("body").inner_text()
        assert "09000000001" not in page.locator("body").inner_text()
        for route in ["businesses","services","visits","bookings","notifications"]:
            page.goto(args.base+"/#/admin/"+route)
            expect(page.locator("table")).to_be_visible(timeout=10000)
            assert page.evaluate("document.documentElement.scrollWidth <= window.innerWidth+2")
    assert not errors,errors
    browser.close()
print("Production-shaped PostgreSQL admin browser desktop/mobile report pages passed.")
