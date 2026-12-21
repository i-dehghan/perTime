"""Production-shaped admin read acceptance. Use only a disposable synthetic PostgreSQL
database and a temporary synthetic admin session token; never test with a real account."""
import argparse
import os
import uuid
from pathlib import Path
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright, expect

parser=argparse.ArgumentParser()
parser.add_argument("--chromium",required=True)
parser.add_argument("--base",default="https://127.0.0.1:5081")
parser.add_argument("--output",default="/tmp/pertime-postgres-admin")
parser.add_argument("--catalog",action="store_true")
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
        font=page.evaluate("async()=>{const f=await document.fonts.load('400 16px Vazirmatn','پرتایم');return {loaded:f.some(x=>x.status==='loaded'),family:getComputedStyle(document.body).fontFamily}}")
        assert font["loaded"] and font["family"].startswith("Vazirmatn") and "IRANSans" not in font["family"] and "Yekan" not in font["family"],font
        assert page.evaluate("document.documentElement.scrollWidth <= window.innerWidth + 2")
        page.screenshot(path=str(out/f"admin-{width}.png"),full_page=True)
        logout=page.get_by_role("button",name="خروج از حساب")
        expect(logout).to_be_visible()
        expect(logout).to_have_css("font-size","13px",timeout=10000)
        assert logout.bounding_box()["height"]>=44
        page.goto(args.base+"/#/admin/categories")
        field=page.get_by_label("نام دسته")
        save=page.get_by_role("button",name="ذخیره",exact=True)
        expect(field).to_be_visible(timeout=10000)
        expect(save).to_be_visible()
        assert abs(field.bounding_box()["height"]-save.bounding_box()["height"])<=1
        if width==1440: assert abs(field.bounding_box()["y"]-save.bounding_box()["y"])<=1
        assert page.evaluate("document.documentElement.scrollWidth <= innerWidth+2")
        page.goto(args.base+"/#/admin/users")
        expect(page.get_by_text("Synthetic account",exact=True)).to_be_visible(timeout=10000)
        assert "••••" in page.locator("body").inner_text()
        assert "09000000001" not in page.locator("body").inner_text()
        for route in ["businesses","services","visits","bookings","notifications"]:
            page.goto(args.base+"/#/admin/"+route)
            expect(page.locator("table")).to_be_visible(timeout=10000)
            assert page.evaluate("document.documentElement.scrollWidth <= window.innerWidth+2")
    if args.catalog:
        page.set_viewport_size({"width":1440,"height":900})
        name="Synthetic browser catalog "+uuid.uuid4().hex[:8]
        page.goto(args.base+"/#/admin/categories")
        expect(page.get_by_label("نام دسته")).to_be_visible(timeout=10000)
        page.get_by_label("نام دسته").fill(name)
        page.get_by_label("تناوب پیش‌فرض (روز)").fill("42")
        page.get_by_role("button",name="ذخیره",exact=True).click()
        expect(page.get_by_role("cell",name=name,exact=True)).to_be_visible(timeout=10000)
        page.reload();expect(page.get_by_role("cell",name=name,exact=True)).to_be_visible(timeout=10000)
        child=name+" child"
        page.get_by_label("نام دسته").fill(child)
        page.get_by_label("دسته اصلی").select_option(label=name)
        page.get_by_label("تناوب پیش‌فرض (روز)").fill("21")
        page.get_by_role("button",name="ذخیره",exact=True).click()
        expect(page.get_by_role("row").filter(has_text=child)).to_be_visible(timeout=10000)
        page.goto(args.base+"/#/admin/fields")
        field="Synthetic browser field"
        expect(page.get_by_label("عنوان")).to_be_visible(timeout=10000)
        page.get_by_label("عنوان").fill(field)
        page.get_by_label("دسته‌بندی").select_option(label=name)
        page.get_by_label("نوع").select_option("select")
        page.get_by_label("گزینه‌ها").fill("الف، ب")
        page.get_by_role("button",name="ذخیره",exact=True).click()
        expect(page.get_by_text(field,exact=True)).to_be_visible(timeout=10000)
        page.goto(args.base+"/#/admin/wallets")
        expect(page.get_by_label("تعرفه هر پیامک (ریال)")).to_be_visible(timeout=10000)
        page.get_by_label("تعرفه هر پیامک (ریال)").fill("۲۳۴۵")
        page.get_by_role("button",name="ذخیره تعرفه").click()
        expect(page.get_by_text("تعرفه ذخیره شد.")).to_be_visible(timeout=10000)
        page.reload()
        expect(page.get_by_label("تعرفه هر پیامک (ریال)")).to_have_value("2345",timeout=10000)
        page.goto(args.base+"/#/admin/settings")
        expect(page.get_by_label("تعداد روز قبل از موعد")).to_be_visible(timeout=10000)
        expect(page.get_by_role("button",name="ذخیره تنظیمات")).to_be_enabled(timeout=10000)
        page.get_by_label("تعداد روز قبل از موعد").fill("6")
        page.get_by_role("button",name="ذخیره تنظیمات").click()
        expect(page.get_by_text("تغییرات ذخیره شد.",exact=True)).to_be_visible(timeout=10000)
        page.reload();expect(page.get_by_label("تعداد روز قبل از موعد")).to_have_value("6")
    assert not errors,errors
    browser.close()
print("Production-shaped PostgreSQL admin browser desktop/mobile report pages passed.")
