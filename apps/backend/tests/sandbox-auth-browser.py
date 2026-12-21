"""Browser acceptance for the explicitly isolated sample-account sign-in flow."""
import argparse, os, re
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright, expect

parser=argparse.ArgumentParser()
parser.add_argument("--chromium",required=True)
parser.add_argument("--base",required=True)
parser.add_argument("--sqlite",action="store_true")
args=parser.parse_args()
expect.set_options(timeout=30000)
address=urlparse(args.base)
assert address.scheme=="https" and address.hostname in ("127.0.0.1","localhost")
api=args.base+"/api/v1/identity"
headers={"X-PerTime-Identity":"1"}
username=os.environ["PERTIME_TEST_ADMIN_USERNAME"]
password=os.environ["PERTIME_TEST_ADMIN_PASSWORD"]

with sync_playwright() as pw:
    browser=pw.chromium.launch(executable_path=args.chromium,args=["--no-sandbox","--disable-dev-shm-usage","--disable-gpu","--single-process"])
    context=browser.new_context(ignore_https_errors=True,viewport={"width":390,"height":844},locale="fa-IR",timezone_id="Asia/Tehran")
    page=context.new_page()
    page.set_default_timeout(30000)
    errors=[];page.on("pageerror",lambda e: errors.append(str(e)))
    mode=page.request.get(api+"/access-mode")
    assert mode.json()=={"testAuthentication":True,"adminPasswordEnabled":True}
    assert "no-store" in mode.headers.get("cache-control","")
    def portal(role):
        context.clear_cookies()
        page.goto(args.base+"/#/")
        page.locator("a.portal-card").filter(has_text={"customer":"پنل مشتریان","provider":"پنل کسب‌وکارها","admin":"پنل مدیریت"}[role]).click()
        expect(page).to_have_url(args.base+f"/#/{role}/login")
        assert page.evaluate("document.documentElement.scrollWidth <= innerWidth+1")
    def otp(role,mobile):
        portal(role)
        page.get_by_role("textbox",name="شماره موبایل").fill(mobile)
        with page.expect_response(lambda r:r.url==api+"/otp/request" and r.request.method=="POST") as receipt:
            page.get_by_role("button",name="دریافت کد ورود").click()
        response=receipt.value
        assert response.ok
        assert "no-store" in response.headers.get("cache-control","")
        payload=response.json()
        assert re.fullmatch(r"[0-9]{6}",payload["testCode"])
        expect(page).to_have_url(args.base+f"/#/{role}/code")
        code=page.get_by_role("textbox",name="کد شش رقمی ورود")
        assert code.input_value()==payload["testCode"], "Server-generated code not autofilled"
        # A separate wrong code attempt must not establish a session.
        code.fill("000000" if payload["testCode"]!="000000" else "111111")
        page.get_by_role("button",name="تأیید",exact=True).click()
        expect(page.get_by_role("alert")).to_contain_text("کد نامعتبر")
        assert page.request.get(api+"/me").status==401
        code.fill(payload["testCode"])
        with page.expect_response(lambda r:r.url==api+"/otp/verify" and r.request.method=="POST", timeout=30000) as verification:
            page.get_by_role("button",name="تأیید",exact=True).click()
        assert verification.value.ok, "Valid server-generated code was not verified"
        expect(page).to_have_url(args.base+f"/#/{role}/home")
        me=page.request.get(api+"/me").json()
        assert me["role"]==role
        replay=page.request.post(api+"/otp/verify",headers=headers,data={
            "mobile":mobile,"role":role,"challengeId":payload["challengeId"],"code":payload["testCode"]})
        assert replay.status==401
        return me["accountId"]
    customer=otp("customer","09000001001")
    response=page.request.get(args.base+("/api/v1/workspace/customer/businesses" if args.sqlite else "/api/v1/operations/customer/businesses"))
    businesses=response.json()["businesses"] if args.sqlite else response.json()
    assert response.ok and len(businesses)==6, "Seeded customer should have real consent-scoped businesses"
    provider=otp("provider","09000002001")
    assert provider!=customer
    if args.sqlite:
        response=page.request.get(args.base+"/api/v1/workspace/businesses")
        assert response.ok and len(response.json())==1, "Provider must own only their seeded business"
    newcomer=otp("customer","09000001988")
    assert newcomer not in (customer,provider)
    if args.sqlite:
        response=page.request.get(args.base+"/api/v1/workspace/customer/businesses")
        assert response.ok and not response.json()["businesses"], "Unrelated new customer must not see seeded businesses"
    portal("admin")
    assert page.get_by_role("textbox",name="شماره موبایل").count()==0
    page.get_by_label("نام کاربری").fill(username)
    page.get_by_label("رمز عبور").fill(password+"-wrong")
    page.get_by_role("button",name="ورود",exact=True).click()
    expect(page.get_by_role("alert")).to_contain_text("صحیح نیست")
    assert page.request.get(api+"/me").status==401
    page.get_by_label("رمز عبور").fill(password)
    page.get_by_role("button",name="ورود",exact=True).click()
    expect(page).to_have_url(args.base+"/#/admin")
    assert page.request.get(api+"/me").json()["role"]=="admin"
    expect(page.locator(".metrics .metric")).to_have_count(4)
    assert not errors,errors
    print("Isolated browser sign-in: no splash, real automatic 6-digit challenge, wrong-code and replay denial, scoped seeded customer/provider and distinct new account, admin password sign-in passed.")
    browser.close()
