"""Isolated test-gateway acceptance: actual compiled app + PostgreSQL, never merchant I/O."""
import argparse, os, re, uuid
from pathlib import Path
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright, expect
parser=argparse.ArgumentParser()
parser.add_argument("--chromium",required=True)
parser.add_argument("--base",required=True)
parser.add_argument("--output",required=True)
args=parser.parse_args()
address=urlparse(args.base)
assert address.scheme=="https" and address.hostname in ("127.0.0.1","localhost")
out=Path(args.output);out.mkdir(parents=True,exist_ok=True)
business=os.environ["PERTIME_TEST_BUSINESS"]
api=args.base+"/api/v1/operations/provider"
headers={"X-PerTime-Identity":"1"}
wallet=api+f"/businesses/{business}/sms-wallet"
payments=api+f"/businesses/{business}/payments"
subscriptions=api+f"/businesses/{business}/subscriptions"
start=api+f"/businesses/{business}/payment-checkout"
checkout=lambda id:api+"/payment-checkout/"+id
with sync_playwright() as pw:
    browser=pw.chromium.launch(executable_path=args.chromium,args=["--no-sandbox","--disable-dev-shm-usage","--disable-gpu","--single-process"])
    context=browser.new_context(ignore_https_errors=True,viewport={"width":390,"height":844},locale="fa-IR",timezone_id="Asia/Tehran")
    def cookie(token):
        return {"name":"__Host-pertime-session","value":token,"url":args.base,"secure":True,"httpOnly":True,"sameSite":"Strict"}
    context.add_cookies([cookie(os.environ["PERTIME_TEST_ADMIN_TOKEN"])])
    page=context.new_page()
    report_url=args.base+"/api/v1/operations/admin/financial-report?days=30"
    initial_report=page.request.get(report_url).json()
    assert not any(r["gateway"]=="pertime-sandbox" for r in initial_report["verifiedFunding"])
    context.clear_cookies()
    context.add_cookies([cookie(os.environ["PERTIME_TEST_PROVIDER_TOKEN"])])
    errors=[];page.on("pageerror",lambda e: errors.append(str(e)))
    assert page.request.get(api+"/payment-capabilities").json()=={"sandboxEnabled":True}
    initial=int(page.request.get(wallet).json()["balanceRial"])
    for invalid in ("0","-10","9223372036854775808","3.5"):
        bad=page.request.post(start,data={"requestId":str(uuid.uuid4()),"purpose":"wallet","amountRial":invalid},headers=headers)
        assert bad.status==400,(invalid,bad.status)
    req={"requestId":str(uuid.uuid4()),"purpose":"wallet","amountRial":"101"}
    r=page.request.post(start,data=req,headers=headers)
    assert r.ok,r.status
    pending=r.json()["intentId"]
    assert page.request.post(start,data=req,headers=headers).json()["intentId"]==pending
    assert page.request.post(start,data={**req,"amountRial":"102"},headers=headers).status==409
    assert page.request.post(checkout(pending)+"/decision",data={"decision":"paid"}).status==403
    assert page.request.post(checkout(pending)+"/decision",data={"decision":"anything"},headers=headers).status==400
    for role,code in (("CUSTOMER",403),("ADMIN",403),("FOREIGN_PROVIDER",404)):
        context.clear_cookies()
        context.add_cookies([cookie(os.environ["PERTIME_TEST_"+role+"_TOKEN"])])
        assert page.request.get(checkout(pending)).status==code,role
        assert page.request.post(checkout(pending)+"/decision",data={"decision":"paid"},headers=headers).status==code
    context.clear_cookies()
    context.add_cookies([cookie(os.environ["PERTIME_TEST_PROVIDER_TOKEN"])])
    assert page.request.post(checkout(pending)+"/decision",data={"decision":"failed"},headers=headers).json()["state"]=="failed"
    assert int(page.request.get(wallet).json()["balanceRial"])==initial
    def open_wallet():
        page.goto(args.base+"/#/provider/wallet?businessId="+business)
        expect(page.get_by_label("مبلغ شارژ (ریال)")).to_be_visible(timeout=15000)
    def enter_checkout(amount):
        page.get_by_label("مبلغ شارژ (ریال)").fill(amount)
        page.get_by_role("button",name="ورود به درگاه تستی").click()
        page.wait_for_url(re.compile(r".*#/provider/payment-checkout/[0-9a-f-]+"),timeout=15000)
        expect(page.get_by_role("heading",name="درگاه پرداخت تستی پرتایم")).to_be_visible()
        return page.url.rsplit("/",1)[1]
    open_wallet()
    paid=enter_checkout("۳۲۱۰")
    page.screenshot(path=str(out/"payment-sandbox-checkout.png"),full_page=True)
    page.get_by_role("button",name="تأیید پرداخت",exact=True).click()
    expect(page.get_by_text("پرداخت تستی موفق؛ شارژ کیف پول ثبت شد.",exact=True)).to_be_visible(timeout=15000)
    assert int(page.request.get(wallet).json()["balanceRial"])==initial+3210
    assert page.request.post(checkout(paid)+"/decision",data={"decision":"paid"},headers=headers).json()["state"]=="settled"
    assert page.request.post(checkout(paid)+"/decision",data={"decision":"failed"},headers=headers).status==409
    assert int(page.request.get(wallet).json()["balanceRial"])==initial+3210
    page.screenshot(path=str(out/"payment-sandbox-success.png"),full_page=True)
    open_wallet()
    failed=enter_checkout("222")
    page.get_by_role("button",name="انصراف / پرداخت ناموفق",exact=True).click()
    expect(page.get_by_text("پرداخت تستی ناموفق؛ کیف پول شارژ نشد.",exact=True)).to_be_visible(timeout=15000)
    assert page.request.post(checkout(failed)+"/decision",data={"decision":"paid"},headers=headers).status==409
    assert int(page.request.get(wallet).json()["balanceRial"])==initial+3210
    states={item["id"]:item["state"] for item in page.request.get(payments).json()}
    assert states[paid]=="settled" and states[failed]=="failed"
    page.screenshot(path=str(out/"payment-sandbox-failed.png"),full_page=True)
    previous=len(page.request.get(subscriptions).json())
    page.goto(args.base+"/#/provider/subscriptions?businessId="+business)
    page.get_by_role("button",name="خرید تستی Synthetic monthly",exact=True).click(timeout=15000)
    page.wait_for_url(re.compile(r".*#/provider/payment-checkout/[0-9a-f-]+"),timeout=15000)
    subid=page.url.rsplit("/",1)[1]
    page.get_by_role("button",name="تأیید پرداخت",exact=True).click()
    expect(page.get_by_text("پرداخت تستی موفق؛ اشتراک ثبت شد.",exact=True)).to_be_visible(timeout=15000)
    assert len(page.request.get(subscriptions).json())==previous+1
    assert page.request.post(checkout(subid)+"/decision",data={"decision":"paid"},headers=headers).json()["state"]=="settled"
    assert len(page.request.get(subscriptions).json())==previous+1
    assert int(page.request.get(wallet).json()["balanceRial"])==initial+3210
    simultaneous=page.request.post(start,data={"requestId":str(uuid.uuid4()),"purpose":"wallet","amountRial":"17"},headers=headers).json()["intentId"]
    results=page.evaluate("""async (url)=>await Promise.all(Array.from({length:6},async()=> (await fetch(url,{method:'POST',headers:{'X-PerTime-Identity':'1','Content-Type':'application/json'},body:JSON.stringify({decision:'paid'})})).status))""",checkout(simultaneous)+"/decision")
    assert results==[200]*6,results
    assert int(page.request.get(wallet).json()["balanceRial"])==initial+3227
    report_url=args.base+"/api/v1/operations/admin/financial-report?days=30"
    assert page.request.get(report_url,headers={"X-PerTime-Panel":"provider"}).status==403
    context.clear_cookies()
    context.add_cookies([cookie(os.environ["PERTIME_TEST_ADMIN_TOKEN"])])
    report=page.request.get(report_url).json()
    assert all(set(r)=={"gateway","purpose","count","amountRial"} for r in report["verifiedFunding"])
    sandbox_rows=[r for r in report["verifiedFunding"] if r["gateway"]=="pertime-sandbox"]
    deposits=next(r for r in sandbox_rows if r["purpose"]=="wallet")
    assert deposits["amountRial"]=="3227" and deposits["count"]==2
    assert next(r for r in sandbox_rows if r["purpose"]=="subscription")["count"]==1
    assert report["smsSettledRial"]==initial_report["smsSettledRial"]
    page.goto(args.base+"/#/admin/financial-report")
    row=page.get_by_role("row").filter(has_text="درگاه آزمایشی پرتایم").filter(has_text="شارژ کیف پول")
    expect(row).to_contain_text("۳٬۲۲۷ ریال",timeout=15000)
    assert page.evaluate("document.documentElement.scrollWidth <= innerWidth+2")
    page.screenshot(path=str(out/"payment-sandbox-financial-report.png"),full_page=True)
    with page.expect_download() as downloaded:
        page.get_by_role("button",name="خروجی CSV خلاصه").click()
    csv=Path(downloaded.value.path()).read_text(encoding="utf-8-sig")
    assert '"درگاه آزمایشی پرتایم","شارژ کیف پول","2","3227"' in csv
    assert not errors,errors
    browser.close()
print("Isolated compiled staging sandbox: durable successful/failed wallet checkout, subscription, exact amounts, ownership, header, idempotency and return verified. No real merchant.")
