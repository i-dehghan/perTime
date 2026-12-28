"""Browser acceptance for the explicitly isolated sample-account sign-in flow."""
import argparse, json, os, re
from types import SimpleNamespace
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright, expect

parser=argparse.ArgumentParser()
parser.add_argument("--chromium",required=True)
parser.add_argument("--base",required=True)
parser.add_argument("--sqlite",action="store_true")
parser.add_argument("--skip-admin",action="store_true")
args=parser.parse_args()
expect.set_options(timeout=30000)
address=urlparse(args.base)
assert address.scheme=="https" and address.hostname in ("127.0.0.1","localhost")
api=args.base+"/api/v1/identity"
headers={"X-PerTime-Identity":"1"}
assert not args.skip_admin or args.sqlite
username=os.environ.get("PERTIME_TEST_ADMIN_USERNAME")
password=os.environ.get("PERTIME_TEST_ADMIN_PASSWORD")
if not args.skip_admin: assert username and password

with sync_playwright() as pw:
    browser=pw.chromium.launch(executable_path=args.chromium,args=["--no-sandbox","--disable-dev-shm-usage","--disable-gpu","--single-process"])
    context=browser.new_context(ignore_https_errors=True,viewport={"width":390,"height":844},locale="fa-IR",timezone_id="Asia/Tehran")
    page=context.new_page()
    page.set_default_timeout(30000)
    errors=[];page.on("pageerror",lambda e: errors.append(str(e)))
    def through_browser(url,method,headers=None,data=None):
        # Use the actual browser network stack on its own origin instead of
        # Playwright's separate Node API transport, which can reuse a closed
        # Angular development proxy socket. No mutation is retried.
        try:
            result=page.evaluate("""async ({url,method,headers,data})=>{
                const options={method,credentials:'same-origin',cache:'no-store',headers:headers||{}};
                if(method!=='GET'){options.headers['Content-Type']='application/json';options.body=JSON.stringify(data||{});}
                const response=await fetch(url,options);
                return {status:response.status,ok:response.ok,headers:Object.fromEntries(response.headers),body:await response.text()};
            }""",{"url":url,"method":method,"headers":headers,"data":data})
            return SimpleNamespace(status=result["status"],ok=result["ok"],headers=result["headers"],json=lambda:json.loads(result["body"]))
        except Exception:
            raise RuntimeError(f"Browser {method} transport failed; not retried") from None
    def read(url,**kwargs):
        if page.url.startswith(args.base+"/"):
            return through_browser(url,"GET",**kwargs)
        try:
            return page.request.get(url,max_retries=2,**kwargs)
        except Exception:
            raise RuntimeError("Browser initial API read transport failed") from None
    def write(url,**kwargs):
        return through_browser(url,"POST",**kwargs)
    mode=read(api+"/access-mode")
    assert mode.json()=={"testAuthentication":True,"adminPasswordEnabled":True,"independentSessions":True}
    assert "no-store" in mode.headers.get("cache-control","")
    def portal(role,clear=True):
        if clear: context.clear_cookies()
        page.goto(args.base+"/#/")
        page.locator("a.portal-card").filter(has_text={"customer":"پنل مشتریان","provider":"پنل کسب‌وکارها","admin":"پنل مدیریت"}[role]).click()
        expect(page).to_have_url(args.base+f"/#/{role}/login")
        assert page.evaluate("document.documentElement.scrollWidth <= innerWidth+1")
    def otp(role,mobile,clear=True):
        portal(role,clear)
        role_headers={**headers,"X-PerTime-Panel":role}
        wrong_panel={**headers,"X-PerTime-Panel":"provider" if role=="customer" else "customer"}
        # Separate production edges pin the panel header; a forged role may not
        # issue an OTP, register, or consume a valid challenge for another role.
        assert write(api+"/otp/request",headers=wrong_panel,data={"mobile":mobile,"role":role}).status==403
        page.get_by_role("textbox",name="شماره موبایل").fill(mobile)
        with page.expect_response(lambda r:r.url==api+"/otp/request" and r.request.method=="POST") as receipt:
            page.get_by_role("button",name="دریافت کد ورود").click()
        response=receipt.value
        assert response.ok
        assert "no-store" in response.headers.get("cache-control","")
        payload=response.json()
        assert re.fullmatch(r"[0-9]{4}",payload["testCode"])
        expect(page).to_have_url(args.base+f"/#/{role}/code")
        code=page.get_by_role("textbox",name="کد چهار رقمی ورود")
        expect(code).to_have_value(payload["testCode"])
        # Autofill is not authentication. Clicking confirm remains mandatory.
        assert read(api+"/me",headers=role_headers).status==401
        assert page.evaluate("!Object.values(localStorage).some(v => v.includes('testCode')) && !Object.values(sessionStorage).some(v => v.includes('testCode'))")
        wrong_panel_payload={"mobile":mobile,"role":role,"challengeId":payload["challengeId"],"code":payload["testCode"],"displayName":"Synthetic panel check"}
        assert write(api+"/otp/verify",headers=wrong_panel,data=wrong_panel_payload).status==403
        assert write(api+f"/{role}/register",headers=wrong_panel,data=wrong_panel_payload).status==403
        # A separate wrong code attempt must not establish a session.
        code.fill("0000" if payload["testCode"]!="0000" else "1111")
        page.get_by_role("button",name="تأیید",exact=True).click()
        expect(page.get_by_role("alert")).to_contain_text("کد نامعتبر")
        assert read(api+"/me",headers=role_headers).status==401
        if args.sqlite:
            previous=payload
            with page.expect_response(lambda r:r.url==api+"/otp/request" and r.request.method=="POST") as resent:
                page.get_by_role("button",name="ارسال دوباره",exact=True).click()
            assert resent.value.ok
            payload=resent.value.json()
            assert payload["challengeId"]!=previous["challengeId"]
            expect(code).to_have_value(payload["testCode"])
            assert write(api+"/otp/verify",headers=headers,data={
                "mobile":mobile,"role":role,"challengeId":previous["challengeId"],"code":previous["testCode"]}).status==401
        else:
            code.fill(payload["testCode"])
        with page.expect_response(lambda r:r.url==api+"/otp/verify" and r.request.method=="POST", timeout=30000) as verification:
            page.get_by_role("button",name="تأیید",exact=True).click()
        assert verification.value.ok, "Valid server-generated code was not verified"
        expect(page).to_have_url(args.base+f"/#/{role}/home")
        me=read(api+"/me",headers=role_headers).json()
        assert me["role"]==role
        if args.sqlite:
            expect(page.locator(".connected .stats" if role=="customer" else ".dashboard-client").first).to_be_visible(timeout=30000)
            # Verify the automatic first impression before the existing reload.
            # All three OTP calls in this fresh browser use distinct role/account pairs.
            first_guide=page.locator("pertime-role-guide")
            welcome="به پنل مشتریان خوش آمدید" if role=="customer" else "به پنل کسب‌وکار خوش آمدید"
            expect(first_guide.get_by_text(welcome,exact=True)).to_be_visible(timeout=30000)
            page.reload()
            expect(page.locator(".connected .stats" if role=="customer" else ".dashboard-client").first).to_be_visible(timeout=30000)
            expect(first_guide.get_by_role("button",name="راهنمای شروع",exact=True)).to_be_visible(timeout=30000)
            expect(first_guide.get_by_text(welcome,exact=True)).to_have_count(0)
        replay=write(api+"/otp/verify",headers=headers,data={
            "mobile":mobile,"role":role,"challengeId":payload["challengeId"],"code":payload["testCode"]})
        assert replay.status==401
        return me["accountId"]
    customer=otp("customer","09000001001")
    if args.sqlite:
        guide=page.locator("pertime-role-guide")
        guide.get_by_role("button",name="راهنمای شروع",exact=True).click()
        expect(guide.get_by_text("به پنل مشتریان خوش آمدید",exact=True)).to_be_visible(timeout=30000)
        expect(guide.get_by_role("heading",name="درخواست عضویت را بررسی کنید")).to_be_visible()
        guide.get_by_role("button",name="بعدی",exact=True).click()
        expect(guide.get_by_role("heading",name="کسب‌وکارهای خود را پیدا کنید")).to_be_visible()
        guide.get_by_role("link",name="باز کردن فهرست کسب‌وکار").click()
        expect(page).to_have_url(args.base+"/#/customer/businesses")
        page.goto(args.base+"/#/customer/home")
        expect(guide.get_by_role("button",name="راهنمای شروع",exact=True)).to_be_visible()
        page.reload()
        expect(guide.get_by_role("button",name="راهنمای شروع",exact=True)).to_be_visible()
        guide.get_by_role("button",name="راهنمای شروع",exact=True).click()
        expect(guide.get_by_role("heading",name="درخواست عضویت را بررسی کنید")).to_be_visible()
        guide.get_by_role("button",name="فعلاً ادامه نمی‌دهم").click()
        assert page.evaluate("Object.keys(localStorage).some(k=>k.startsWith('pertime.guide.v2.customer.')&&localStorage.getItem(k)==='seen')")
        assert not page.evaluate("Object.keys(localStorage).some(k=>k.startsWith('pertime.guide.v2.provider.'))")
    response=read(args.base+("/api/v1/workspace/customer/businesses" if args.sqlite else "/api/v1/operations/customer/businesses"))
    businesses=response.json()["businesses"] if args.sqlite else response.json()
    assert response.ok and len(businesses)==6, "Seeded customer should have real consent-scoped businesses"
    provider=otp("provider","09000002001",clear=False)
    assert provider!=customer
    if args.sqlite:
        guide=page.locator("pertime-role-guide")
        guide.get_by_role("button",name="راهنمای شروع",exact=True).click()
        expect(guide.get_by_text("به پنل کسب‌وکار خوش آمدید",exact=True)).to_be_visible(timeout=30000)
        expect(guide.get_by_role("heading",name="اطلاعات کسب‌وکار را ثبت کنید")).to_be_visible()
        page.set_viewport_size({"width":320,"height":700})
        assert page.evaluate("document.documentElement.scrollWidth <= innerWidth+2")
        page.set_viewport_size({"width":390,"height":844})
        for _ in range(5):guide.get_by_role("button",name="بعدی",exact=True).click()
        expect(guide.get_by_role("heading",name="نوبت‌ها و پذیرش مشتری را مدیریت کنید")).to_be_visible()
        guide.get_by_role("button",name="پایان راهنما",exact=True).click()
        page.reload()
        expect(guide.get_by_role("button",name="راهنمای شروع",exact=True)).to_be_visible()
        assert page.evaluate("Object.keys(localStorage).some(k=>k.startsWith('pertime.guide.v2.provider.')&&localStorage.getItem(k)==='seen')")
        response=read(args.base+"/api/v1/workspace/businesses",headers={"X-PerTime-Panel":"provider"})
        assert response.ok and len(response.json())==1, "Provider must own only their seeded business"
        business_id=str(response.json()[0]["id"])
        provider_headers={"X-PerTime-Panel":"provider","X-PerTime-Workspace":"1"}
        prefix=args.base+"/api/v1/workspace"
        unrelated=next(c["id"] for c in read(prefix+"/categories",headers=provider_headers).json() if c["name"]=="آرایشگاه")
        assert write(prefix+"/businesses/"+business_id+"/services",headers=provider_headers,data={"categoryId":unrelated,"name":"Synthetic foreign-category service","intervalDays":30}).status==404
        page.goto(args.base+"/#/provider/visit?businessId="+business_id)
        expect(page.get_by_label("نوع خدمت",exact=True)).to_be_visible(timeout=30000)
        expect(page.get_by_label("دسته‌بندی",exact=True)).to_have_count(0)
        options=page.get_by_label("نوع خدمت",exact=True).locator("option").all_text_contents()
        assert options==["انتخاب کنید","بازدید دوره‌ای خودرو","بازدید ترمز"],options
        page.get_by_label("نوع خدمت",exact=True).select_option(label="بازدید دوره‌ای خودرو")
        expect(page.get_by_label("کارکرد خودرو",exact=False)).to_be_visible()
    assert read(api+"/me",headers={"X-PerTime-Panel":"customer"}).json()["accountId"]==customer
    assert write(api+"/logout",headers={**headers,"X-PerTime-Panel":"customer"},data={}).ok
    new_mobile="09000001989" if args.sqlite and address.hostname=="localhost" else "09000001988"
    newcomer=otp("customer",new_mobile,clear=False)
    assert newcomer not in (customer,provider)
    if args.sqlite:
        response=read(args.base+"/api/v1/workspace/customer/businesses",headers={"X-PerTime-Panel":"customer"})
        assert response.ok and not response.json()["businesses"], "Unrelated new customer must not see seeded businesses"
        # Complete membership through the actual provider and customer screens.
        page.goto(args.base+"/#/provider/home")
        invite=page.get_by_role("link",name="درخواست عضویت مشتری جدید")
        expect(invite).to_be_visible(timeout=30000)
        invite.click()
        expect(page.get_by_role("heading",name="ارتباط با مشتریان")).to_be_visible()
        mobile_input=page.get_by_label("شماره موبایل مشتری")
        invite_button=page.get_by_role("button",name="ثبت درخواست ارتباط")
        expect(mobile_input).to_be_visible()
        assert mobile_input.bounding_box()["height"]>=44 and invite_button.bounding_box()["height"]>=44
        assert invite_button.bounding_box()["y"]-mobile_input.bounding_box()["y"]-mobile_input.bounding_box()["height"]>=12
        assert page.evaluate("document.documentElement.scrollWidth <= innerWidth+2")
        mobile_input.fill(new_mobile)
        page.get_by_role("button",name="ثبت درخواست ارتباط").click()
        expect(page.get_by_text("درخواست ارتباط ثبت شد. وضعیت و جهت درخواست در فهرست مشخص است. پیامک ارسال نشده است.")).to_be_visible()
        invitation=page.locator(".request-card").filter(has_text="••••"+new_mobile[-4:])
        expect(invitation.get_by_text("دعوت کسب‌وکار",exact=False)).to_be_visible()
        expect(invitation.get_by_text("در انتظار تأیید",exact=True)).to_be_visible()
        page.goto(args.base+"/#/customer/businesses")
        page.get_by_role("link",name="درخواست‌های عضویت و ارتباط",exact=True).click()
        pending=page.locator("article").filter(has_text="تعمیرگاه خودرو آفتاب")
        expect(pending.get_by_role("button",name="پذیرش درخواست")).to_be_visible()
        pending.get_by_role("button",name="پذیرش درخواست").click()
        pending.get_by_role("button",name="تأیید انتخاب").click()
        expect(pending.get_by_text("تأیید شده",exact=True)).to_be_visible()
        page.goto(args.base+"/#/provider/notifications")
        expect(page.get_by_text("عضویت مشتری تأیید شد",exact=True).first).to_be_visible(timeout=30000)
        expect(page.locator("pertime-preview-nav a").filter(has_text="اعلان‌ها")).to_have_attribute("aria-current","page")
        page.goto(args.base+"/#/customer/businesses")
        expect(page.get_by_text("تعمیرگاه خودرو آفتاب",exact=True)).to_be_visible(timeout=30000)
        page.get_by_role("link",name="درخواست‌های عضویت و ارتباط",exact=True).click()
        pending=page.locator("article").filter(has_text="تعمیرگاه خودرو آفتاب")
        pending.get_by_role("button",name="لغو رضایت").click()
        pending.get_by_role("button",name="تأیید انتخاب").click()
        expect(pending.get_by_text("رضایت لغو شد",exact=True)).to_be_visible()
        page.goto(args.base+"/#/customer/businesses")
        public_card=page.locator('.directory-card-wrap[data-member="false"]').filter(has_text="تعمیرگاه خودرو آفتاب")
        expect(public_card).to_be_visible(timeout=30000)
        expect(public_card.get_by_text("عضویت لغو شده")).to_be_visible()
        # The sole public link opens only the discovery projection; private member
        # details/actions and photos remain unavailable after revocation.
        expect(public_card.get_by_role("link",name="پروفایل تعمیرگاه خودرو آفتاب")).to_have_attribute("href",f"#/customer/business-profile?business={business_id}")
        expect(public_card.locator("a")).to_have_count(1)
        expect(public_card.locator("button, .business-card-photo, a[href*='/customer/details']")).to_have_count(0)
        assert not read(args.base+"/api/v1/workspace/customer/businesses",headers={"X-PerTime-Panel":"customer"}).json()["businesses"]
    if args.sqlite:
        # The two light panels use the same compact, accessible logout control.
        for role in ["customer","provider"]:
            page.goto(args.base+f"/#/{role}/profile")
            # Hash transitions retain the previous route while the session guard
            # runs. Locate the new role's profile, not the previous role's button.
            panel_class="provider" if role=="provider" else "customer-cards"
            profile=page.locator(f"pertime-design-preview main.{panel_class} pertime-preview-profile")
            expect(profile).to_be_visible(timeout=30000)
            logout=profile.get_by_role("button",name="خروج از حساب")
            expect(logout).to_be_visible(timeout=30000)
            expect(logout).to_have_css("font-size","13px",timeout=10000)
            assert logout.bounding_box()["height"]>=44
    if args.skip_admin:
        for role,expected in [("customer",newcomer),("provider",provider)]:
            assert read(api+"/me",headers={"X-PerTime-Panel":role}).json()["accountId"]==expected
            page.goto(args.base+f"/#/{role}/login")
            expect(page).to_have_url(args.base+f"/#/{role}/home")
            expect(page.locator(".connected .stats" if role=="customer" else ".dashboard-client").first).to_be_visible()
        page.goto(args.base+"/#/admin/users")
        expect(page).to_have_url(args.base+"/#/admin/login")
        assert not errors,errors
        print("SQLite browser: visible seeded customer/provider dashboards, refresh, independent sign-in/logout, login re-entry and anonymous admin guard passed.")
        browser.close()
        raise SystemExit(0)
    portal("admin",clear=False)
    admin_headers={"X-PerTime-Panel":"admin"}
    assert write(api+"/admin/login",headers={**headers,"X-PerTime-Panel":"customer"},data={"username":"synthetic","password":"synthetic"}).status==403
    assert page.get_by_role("textbox",name="شماره موبایل").count()==0
    page.get_by_label("نام کاربری").fill(username)
    page.get_by_label("رمز عبور").fill(password+"-wrong")
    page.get_by_role("button",name="ورود",exact=True).click()
    expect(page.get_by_role("alert")).to_contain_text("صحیح نیست")
    assert read(api+"/me",headers=admin_headers).status==401
    page.get_by_label("رمز عبور").fill(password)
    page.get_by_role("button",name="ورود",exact=True).click()
    expect(page).to_have_url(args.base+"/#/admin")
    assert read(api+"/me",headers=admin_headers).json()["role"]=="admin"
    expect(page.locator(".metrics .metric")).to_have_count(4)
    if args.sqlite:
        # Actual SQLite category form: desktop horizontal alignment, mobile stacking,
        # and edit mode save/cancel buttons, without mutating seeded categories.
        for width in [1440,390]:
            page.set_viewport_size({"width":width,"height":900})
            page.goto(args.base+"/#/admin/categories")
            field=page.get_by_label("نام دسته")
            save=page.get_by_role("button",name="ذخیره",exact=True)
            expect(field).to_be_visible(timeout=30000)
            expect(save).to_be_visible()
            assert abs(field.bounding_box()["height"]-save.bounding_box()["height"])<=1
            if width==1440: assert abs(field.bounding_box()["y"]-save.bounding_box()["y"])<=1
            page.get_by_role("button",name="ویرایش",exact=True).first.click()
            cancel=page.get_by_role("button",name="انصراف")
            expect(cancel).to_be_visible()
            assert abs(cancel.bounding_box()["y"]-save.bounding_box()["y"])<=1
            assert abs(cancel.bounding_box()["height"]-save.bounding_box()["height"])<=1
            if width==1440: assert abs(field.bounding_box()["y"]-save.bounding_box()["y"])<=1
            cancel.click()
            assert page.evaluate("document.documentElement.scrollWidth <= innerWidth+2")
        page.goto(args.base+"/#/admin")
        expect(page.locator(".metrics .metric")).to_have_count(4,timeout=30000)
        logout=page.get_by_role("button",name="خروج از حساب")
        expect(logout).to_be_visible()
        expect(logout).to_have_css("font-size","13px",timeout=10000)
        assert logout.bounding_box()["height"]>=44
    # All three roles coexist in the same browser and each login reopens its own panel.
    prefix="__Host-pertime-local-" if args.sqlite else "__Host-pertime-session-"
    assert {c["name"] for c in context.cookies()} >= {prefix+role for role in ("customer","provider","admin")}
    for role,expected in [("customer",newcomer),("provider",provider)]:
        assert read(api+"/me",headers={"X-PerTime-Panel":role}).json()["accountId"]==expected
        page.goto(args.base+f"/#/{role}/login")
        expect(page).to_have_url(args.base+f"/#/{role}/home")
        if args.sqlite:
            expect(page.locator(".connected .stats" if role=="customer" else ".dashboard-client").first).to_be_visible()
    page.goto(args.base+"/#/admin/login")
    expect(page).to_have_url(args.base+"/#/admin")
    expect(page.locator(".metrics .metric")).to_have_count(4)
    page.get_by_role("button",name="خروج از حساب").click()
    expect(page.get_by_role("link",name="ورود به پنل مدیریت")).to_be_visible()
    assert read(api+"/me",headers=admin_headers).status==401
    assert read(api+"/me",headers={"X-PerTime-Panel":"customer"}).json()["accountId"]==newcomer
    assert read(api+"/me",headers={"X-PerTime-Panel":"provider"}).json()["accountId"]==provider
    if args.sqlite:
        page.goto(args.base+"/#/admin/users")
        expect(page).to_have_url(args.base+"/#/admin/login")
    assert not errors,errors
    print("Isolated browser sign-in: no splash, real automatic 4-digit challenge, wrong-code and replay denial, scoped seeded customer/provider and distinct new account, admin password sign-in passed.")
    browser.close()
