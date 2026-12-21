"""Verify Figma-aligned dashboard controls and real category data using synthetic HTTPS sessions."""
import argparse, os
from pathlib import Path
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright, expect
parser=argparse.ArgumentParser()
parser.add_argument("--chromium",required=True)
parser.add_argument("--base",default="https://127.0.0.1:5081")
parser.add_argument("--output",default="/tmp/pertime-dashboard-design")
args=parser.parse_args()
address=urlparse(args.base)
assert address.scheme=="https" and address.hostname in ("127.0.0.1","localhost")
out=Path(args.output);out.mkdir(parents=True,exist_ok=True)
with sync_playwright() as pw:
    browser=pw.chromium.launch(executable_path=args.chromium,args=["--no-sandbox","--disable-dev-shm-usage","--disable-gpu","--single-process"])
    context=browser.new_context(ignore_https_errors=True,locale="fa-IR",timezone_id="Asia/Tehran")
    page=context.new_page()
    errors=[];page.on("pageerror",lambda e: errors.append(str(e)))
    for role in ("customer","provider"):
        context.clear_cookies()
        context.add_cookies([{"name":"__Host-pertime-session","value":os.environ["PERTIME_TEST_"+role.upper()+"_TOKEN"],"url":args.base,"secure":True,"httpOnly":True,"sameSite":"Strict"}])
        for width in (390,320):
            page.set_viewport_size({"width":width,"height":844})
            query="?businessId="+os.environ["PERTIME_TEST_BUSINESS"] if role=="provider" else ""
            page.goto(args.base+"/#/"+role+"/home"+query)
            ring=page.locator("pertime-weekly-due-ring")
            expect(ring).to_be_visible(timeout=15000)
            expect(ring.locator("img")).to_have_count(8)
            assert ring.locator("img").evaluate_all("(images)=>images.every(i=>i.complete&&i.naturalWidth>0)")
            assert ring.evaluate("(e)=>e.getBoundingClientRect().width <= innerWidth")
            today=ring.get_by_role("button",name="مشاهده موعد امروز")
            today.click();expect(ring.get_by_role("button",name="مشاهده همه موعدها")).to_have_attribute("aria-pressed","true")
            ring.get_by_role("button",name="مشاهده همه موعدها").click()
            assert page.evaluate("document.documentElement.scrollWidth <= innerWidth+2")
            page.screenshot(path=str(out/f"{role}-{width}.png"),full_page=True)
        page.goto(args.base+"/#/"+role+"/profile")
        expect(page.get_by_text("Synthetic account" if role=="customer" else "Synthetic owner",exact=True)).to_be_visible(timeout=15000)
        expect(page.get_by_text("••••0001" if role=="customer" else "••••0005",exact=True)).to_be_visible()
        if role=="customer":
            page.goto(args.base+"/#/customer/businesses")
            expect(page.get_by_role("button",name="Synthetic category",exact=True)).to_be_visible(timeout=15000)
            page.get_by_role("button",name="Synthetic category",exact=True).click()
            expect(page.get_by_role("link",name="Allowed business",exact=False)).to_be_visible()
            grid=page.locator(".directory-grid")
            expect(grid).to_be_visible()
            assert len(grid.evaluate("(e)=>getComputedStyle(e).gridTemplateColumns.split(' ')"))==2
            assert grid.locator("img").evaluate_all("(images)=>images.every(i=>i.complete&&i.naturalWidth>0)")
            page.screenshot(path=str(out/"customer-directory.png"),full_page=True)
            bookmark=page.get_by_role("button",name="نشان کردن Allowed business",exact=True)
            expect(bookmark).to_be_visible()
            bookmark.click()
            expect(page.get_by_role("button",name="حذف نشان Allowed business",exact=True)).to_have_attribute("aria-pressed","true")
            page.reload()
            expect(page.get_by_role("button",name="حذف نشان Allowed business",exact=True)).to_be_visible(timeout=15000)
            page.get_by_role("button",name="نشان‌شده‌ها",exact=True).click()
            expect(page.get_by_role("link",name="Allowed business",exact=False)).to_be_visible()
            page.get_by_role("button",name="حذف نشان Allowed business",exact=True).click()
            expect(page.get_by_text("کسب‌وکار نشان‌شده‌ای وجود ندارد.",exact=True)).to_be_visible()
            assert page.evaluate("document.documentElement.scrollWidth <= innerWidth+2")
    assert not errors,errors
    browser.close()
print("Production-shaped dashboard mobile geometry, real category, Figma assets and today filter checks passed.")
