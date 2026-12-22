"""Browser acceptance for real PostgreSQL visit creation and scoped customer history.
Requires loopback synthetic host, synthetic provider/customer cookies, and fixture business."""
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
def cookie(token):
    return {"name":"__Host-pertime-session","value":token,"url":args.base,"secure":True,"httpOnly":True,"sameSite":"Strict"}
business=os.environ["PERTIME_TEST_BUSINESS"]
field_value="Browser field "+uuid.uuid4().hex[:8]
owner_field="Browser service field "+uuid.uuid4().hex[:6]
owner_value="Browser own value "+uuid.uuid4().hex[:6]
with sync_playwright() as pw:
    browser=pw.chromium.launch(executable_path=args.chromium,args=["--no-sandbox","--disable-dev-shm-usage","--disable-gpu","--single-process"])
    context=browser.new_context(ignore_https_errors=True,viewport={"width":390,"height":844},locale="fa-IR",timezone_id="Asia/Tehran")
    context.add_cookies([cookie(os.environ["PERTIME_TEST_ADMIN_TOKEN"])])
    catalog=args.base+"/api/v1/operations/admin"
    response=context.request.get(catalog+"/categories")
    assert response.ok
    category=next(c["id"] for c in response.json() if c["name"]=="Synthetic category")
    fields=context.request.get(catalog+"/fields")
    assert fields.ok
    if not any(f["categoryId"]==category and f["label"]=="Browser required field" for f in fields.json()):
        created=context.request.post(catalog+"/fields",headers={"X-PerTime-Identity":"1"},data={"categoryId":category,"label":"Browser required field","type":"text","required":True,"options":[]})
        assert created.ok
    context.clear_cookies()
    context.add_cookies([cookie(os.environ["PERTIME_TEST_PROVIDER_TOKEN"])])
    page=context.new_page()
    page.goto(args.base+"/#/provider/services?businessId="+business)
    offered=page.locator("article.service-management").filter(has_text="Synthetic service revision")
    expect(offered).to_be_visible(timeout=15000)
    offered.get_by_role("button",name="فیلدهای اختصاصی",exact=True).click()
    editor=page.locator(".service-fields")
    expect(editor.get_by_text("Browser required field",exact=False)).to_be_visible()
    editor.get_by_label("عنوان فیلد").fill(owner_field)
    editor.get_by_role("button",name="افزودن فیلد اختیاری").click()
    expect(editor.get_by_text(owner_field,exact=True)).to_be_visible(timeout=10000)
    assert page.evaluate("document.documentElement.scrollWidth <= innerWidth+2")
    page.goto(args.base+"/#/provider/visit?businessId="+business)
    expect(page.get_by_text("ثبت مراجعه جدید",exact=True)).to_be_visible(timeout=15000)
    page.get_by_label("انتخاب مشتری").select_option(label="Synthetic account")
    expect(page.get_by_label("دسته‌بندی",exact=True)).to_have_count(0)
    page.get_by_label("نوع خدمت",exact=True).select_option(label="Synthetic service revision")
    page.get_by_label("Browser required field",exact=False).fill(field_value)
    page.get_by_label(owner_field,exact=False).fill(owner_value)
    page.get_by_label("توضیحات",exact=True).fill("Browser private note")
    page.get_by_role("button",name="ذخیره مراجعه").click()
    expect(page.get_by_text("مراجعه ذخیره شد.",exact=True)).to_be_visible(timeout=10000)
    expect(page.get_by_text(field_value,exact=True)).to_be_visible()
    expect(page.get_by_text(owner_value,exact=True)).to_be_visible()
    page.goto(args.base+"/#/provider/history?businessId="+business)
    expect(page.get_by_text(field_value,exact=True)).to_be_visible(timeout=10000)
    expect(page.get_by_text(owner_value,exact=True)).to_be_visible()
    page.goto(args.base+"/#/provider/services?businessId="+business)
    offered.get_by_role("button",name="فیلدهای اختصاصی",exact=True).click()
    field_row=editor.locator("article.service-management").filter(has_text=owner_field)
    field_row.get_by_role("button",name="غیرفعال‌سازی فیلد").click()
    expect(field_row.get_by_role("button",name="فعال‌سازی فیلد",exact=True)).to_be_visible(timeout=10000)
    page.goto(args.base+"/#/provider/visit?businessId="+business)
    expect(page.get_by_label("نوع خدمت",exact=True)).to_be_visible()
    page.get_by_label("نوع خدمت",exact=True).select_option(label="Synthetic service revision")
    expect(page.get_by_label("Browser required field",exact=False)).to_be_visible()
    expect(page.get_by_label(owner_field,exact=False)).to_have_count(0)
    page.goto(args.base+"/#/provider/history?businessId="+business)
    expect(page.get_by_text(owner_value,exact=True)).to_be_visible(timeout=10000)
    context.clear_cookies()
    context.add_cookies([cookie(os.environ["PERTIME_TEST_CUSTOMER_TOKEN"])])
    page.goto(args.base+"/#/customer/details?business="+business)
    # Hash navigation can leave the prior provider view mounted while the route
    # guard resolves. Assert on the actual customer component, not matching text
    # in the old provider history; also verify the server response itself.
    expect(page.locator("pertime-provider-clients")).to_have_count(0,timeout=15000)
    customer_view=page.locator("pertime-customer-connected")
    expect(customer_view).to_be_visible(timeout=15000)
    expect(customer_view.get_by_text("Browser required field: "+field_value,exact=True)).to_be_visible(timeout=15000)
    expect(customer_view.get_by_text(owner_field+": "+owner_value,exact=True)).to_be_visible(timeout=15000)
    history=context.request.get(args.base+"/api/v1/operations/customer/businesses/"+business+"/visit-history")
    assert history.ok and "Browser private note" not in history.text()
    assert "Browser private note" not in customer_view.inner_text()
    assert page.evaluate("document.documentElement.scrollWidth <= innerWidth+2")
    browser.close()
print("Production-shaped provider visit and customer history browser checks passed.")
