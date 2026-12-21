"""Verify Angular PWA offline shell, never-cache protected API and recovery with synthetic HTTPS session."""
import argparse, os
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright, expect
parser=argparse.ArgumentParser()
parser.add_argument("--chromium",required=True)
parser.add_argument("--base",default="https://127.0.0.1:5081")
args=parser.parse_args()
address=urlparse(args.base)
assert address.scheme=="https" and address.hostname in ("127.0.0.1","localhost")
with sync_playwright() as pw:
    browser=pw.chromium.launch(executable_path=args.chromium,args=["--no-sandbox","--disable-dev-shm-usage","--disable-gpu","--single-process","--ignore-certificate-errors"])
    context=browser.new_context(ignore_https_errors=True,viewport={"width":390,"height":844},locale="fa-IR",timezone_id="Asia/Tehran")
    context.add_cookies([{"name":"__Host-pertime-session","value":os.environ["PERTIME_TEST_CUSTOMER_TOKEN"],"url":args.base,"secure":True,"httpOnly":True,"sameSite":"Strict"}])
    page=context.new_page()
    page.goto(args.base+"/")
    expect(page.get_by_role("heading",name="پرتایم",exact=True)).to_be_visible(timeout=15000)
    page.wait_for_function("navigator.serviceWorker && navigator.serviceWorker.controller !== null",timeout=30000)
    manifest=page.evaluate("fetch('/manifest.webmanifest').then(r=>r.json())")
    assert manifest["lang"]=="fa" and manifest["dir"]=="rtl" and manifest["display"]=="standalone" and len(manifest["shortcuts"])==3
    assert {i["sizes"] for i in manifest["icons"]}=={"192x192","512x512"}
    assert page.evaluate("fetch('/api/v1/identity/me').then(r=>r.ok&&r.headers.get('cache-control')==='no-store')")
    assert page.evaluate("fetch('/api/v1/operations/customer/businesses').then(r=>r.ok&&r.headers.get('cache-control')==='no-store')")
    page.goto(args.base+"/#/customer/businesses")
    expect(page.get_by_role("link",name="Allowed business",exact=False)).to_be_visible(timeout=15000)
    cached=page.evaluate("async()=>{const out=[];for(const k of await caches.keys())for(const r of await (await caches.open(k)).keys())out.push(new URL(r.url).pathname);return out}")
    assert cached and "/index.html" in cached
    assert not any(p.startswith(("/api/","/health/","/openapi/","/swagger/")) for p in cached)
    assert "/assets/figma/customer-week-ring.svg" in cached
    context.set_offline(True)
    expect(page.locator("pertime-pwa-status .offline")).to_be_visible(timeout=5000)
    assert page.evaluate("fetch('/api/v1/identity/me').then(r=>r.ok).catch(()=>false)") is False
    assert page.evaluate("fetch('/api/v1/operations/customer/businesses').then(r=>r.ok).catch(()=>false)") is False
    # Simulate browsers whose navigator flag remains online after cached navigation.
    context.add_init_script("Object.defineProperty(navigator, 'onLine', {get: () => true});")
    page.goto(args.base+"/")
    expect(page.get_by_role("heading",name="پرتایم",exact=True)).to_be_visible(timeout=15000)
    expect(page.locator("pertime-pwa-status .offline")).to_be_visible(timeout=10000)
    page.goto(args.base+"/#/customer/businesses")
    expect(page.get_by_role("link",name="Allowed business",exact=False)).to_have_count(0)
    context.set_offline(False)
    expect(page.locator("pertime-pwa-status .offline")).to_have_count(0,timeout=15000)
    page.reload()
    expect(page.get_by_role("link",name="Allowed business",exact=False)).to_be_visible(timeout=15000)
    logout=context.request.post(args.base+"/api/v1/identity/logout",headers={"X-PerTime-Identity":"1"},data={})
    assert logout.status==204
    assert context.request.get(args.base+"/api/v1/identity/me").status==401
    page.reload()
    expect(page.get_by_role("link",name="Allowed business",exact=False)).to_have_count(0)
    browser.close()
print("Production PWA service worker, offline shell, API cache exclusion, reconnect and post-logout privacy checks passed.")
