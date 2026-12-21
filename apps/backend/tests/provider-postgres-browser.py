"""Browser acceptance for PostgreSQL provider profile and catalog, synthetic session only."""
import argparse, os, uuid
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright, expect
parser=argparse.ArgumentParser()
parser.add_argument("--chromium",required=True)
parser.add_argument("--base",default="https://127.0.0.1:5081")
args=parser.parse_args()
address=urlparse(args.base)
if address.scheme!="https" or address.hostname not in ("127.0.0.1","localhost"):
    raise SystemExit("Require loopback HTTPS synthetic host.")
with sync_playwright() as pw:
    browser=pw.chromium.launch(executable_path=args.chromium,args=["--no-sandbox","--disable-dev-shm-usage","--disable-gpu","--single-process"])
    context=browser.new_context(ignore_https_errors=True,viewport={"width":390,"height":844},locale="fa-IR",timezone_id="Asia/Tehran")
    context.add_cookies([{"name":"__Host-pertime-session","value":os.environ["PERTIME_TEST_TOKEN"],"url":args.base,"secure":True,"httpOnly":True,"sameSite":"Strict"}])
    page=context.new_page()
    page.goto(args.base+"/#/provider/setup")
    expect(page.get_by_label("نام کسب‌وکار",exact=True)).to_be_visible(timeout=15000)
    page.get_by_label("کسب‌وکار",exact=True).select_option("")
    store="Synthetic browser business "+uuid.uuid4().hex[:6]
    for label,value in [("نام","Synthetic"),("نام خانوادگی","Browser"),("نام کسب‌وکار",store),("استان محل کار","Tehran"),("شهر محل کار","Tehran"),("آدرس محل کار","Synthetic address")]:
        page.get_by_label(label,exact=True).fill(value)
    page.get_by_role("button",name="ذخیره اطلاعات").click()
    expect(page.get_by_text("مشخصات کسب‌وکار در سرور ذخیره شد.",exact=True)).to_be_visible(timeout=10000)
    page.goto(args.base+"/#/provider/category")
    page.get_by_role("button",name="HTTP synthetic catalog",exact=True).click()
    expect(page.get_by_role("link",name="ادامه")).to_be_visible(timeout=10000)
    page.goto(args.base+"/#/provider/services")
    service="Synthetic browser service "+uuid.uuid4().hex[:6]
    page.get_by_label("نام خدمت",exact=True).fill(service)
    page.get_by_label("تناوب (روز)",exact=True).fill("30")
    page.get_by_role("button",name="ثبت خدمت").click()
    expect(page.get_by_text(service+" — 30 روز",exact=True)).to_be_visible(timeout=10000)
    page.goto(args.base+"/#/provider/home")
    expect(page.get_by_label("کسب‌وکار")).to_be_visible(timeout=10000)
    assert page.evaluate("document.documentElement.scrollWidth <= innerWidth+2")
    browser.close()
print("Production-shaped provider profile, category and service browser checks passed.")
