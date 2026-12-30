"""Actual ZXing video decoding of application-issued QR images.

Uses a Chromium virtual camera stream, not a mock of the QR reader or API.
Synthetic loopback SQLite only; opaque codes are never printed or retained.
"""
import argparse
import base64
import hashlib
import subprocess
import re
import tempfile
from pathlib import Path
from urllib.parse import urlsplit
from playwright.sync_api import sync_playwright, expect

parser = argparse.ArgumentParser()
parser.add_argument("--base", required=True)
parser.add_argument("--chromium", required=True)
parser.add_argument("--only-invitation", action="store_true", help="Focused local retry; CI always uses the full default suite.")
args = parser.parse_args()
base = args.base.rstrip("/")
assert urlsplit(base).scheme == "https" and urlsplit(base).hostname in ("localhost", "127.0.0.1")
expect.set_options(timeout=30000)
common = ["--no-sandbox", "--disable-dev-shm-usage", "--disable-gpu", "--single-process"]

# Observe native streams without replacing the browser's capture operation.
track_observer = """(() => {
  const tracks = [];
  Object.defineProperty(window, '__testCameraTracks', {value: tracks});
  const get = MediaDevices.prototype.getUserMedia;
  MediaDevices.prototype.getUserMedia = async function(...args) {
    const stream = await get.apply(this, args);
    tracks.push(...stream.getTracks());
    return stream;
  };
})();"""

def camera_file(path, page, image):
    # The exact pixels rendered by the real application's QR image, placed
    # onto a white camera frame with a sufficient quiet zone. No decoder or
    # QR payload is stubbed. YUV4MPEG2 is Chromium's virtual camera format.
    luminance = page.evaluate("""async image => {
      const canvas = document.createElement('canvas');
      canvas.width = 640; canvas.height = 480;
      const ctx = canvas.getContext('2d');
      ctx.fillStyle = '#fff'; ctx.fillRect(0, 0, 640, 480);
      ctx.imageSmoothingEnabled = false;
      if (image) { await image.decode(); const size=Math.min(image.naturalWidth,image.naturalHeight,440); ctx.drawImage(image, (640-size)/2, (480-size)/2, size, size); }
      const rgba = ctx.getImageData(0, 0, 640, 480).data;
      const y = new Uint8Array(640 * 480);
      for (let i=0;i<y.length;i++) y[i] = Math.round(16 + rgba[i*4] * 219 / 255);
      let result = '';
      for (let i=0;i<y.length;i+=4096) result += String.fromCharCode(...y.subarray(i,i+4096));
      return btoa(result);
    }""", image.element_handle() if image is not None else None)
    y = base64.b64decode(luminance)
    assert len(y) == 640 * 480
    frame = b"FRAME\n" + y + bytes([128]) * (640 * 480 // 2)
    with path.open("wb") as stream:
        stream.write(b"YUV4MPEG2 W640 H480 F10:1 Ip A1:1 C420jpeg\n")
        for _ in range(10):
            stream.write(frame)

def login(page, role, mobile):
    page.goto(base + f"/#/{role}/login")
    page.get_by_role("textbox", name="شماره موبایل").fill(mobile)
    with page.expect_response(lambda r: r.url.endswith("/api/v1/identity/otp/request") and r.request.method == "POST") as response:
        page.get_by_role("button", name="دریافت کد ورود").click()
    data = response.value.json()
    assert response.value.ok and len(data["testCode"]) == 4
    code_input = page.get_by_role("textbox", name="کد چهار رقمی ورود")
    expect(code_input).to_be_visible()
    page.wait_for_function("([el, code]) => el.value === code", arg=[code_input.element_handle(), data["testCode"]])
    page.get_by_role("button", name="تأیید", exact=True).click()
    expect(page).to_have_url(base + f"/#/{role}/home")
    del data

def new_page(browser):
    context = browser.new_context(ignore_https_errors=True, locale="fa-IR",
        timezone_id="Asia/Tehran", service_workers="block", viewport={"width": 390, "height": 844},
        is_mobile=True, has_touch=True, device_scale_factor=2)
    context.add_init_script(track_observer)
    page = context.new_page()
    return context, page

def assert_capture_stopped(page):
    page.wait_for_function("""window.__testCameraTracks.length >= 1 &&
      window.__testCameraTracks.every(track => track.readyState === 'ended')""")
    assert page.evaluate("document.documentElement.scrollWidth <= innerWidth+1")

def launch_camera(pw, path, *, permit=True):
    return pw.chromium.launch(executable_path=args.chromium,
        args=common + ["--use-fake-device-for-media-stream", f"--use-file-for-fake-video-capture={path}"] +
        (["--use-fake-ui-for-media-stream"] if permit else []))

with tempfile.TemporaryDirectory(prefix="pertime-camera-") as tmp, sync_playwright() as pw:
    path = Path(tmp)
    if not args.only_invitation:
        # Issue the QR as the customer through the real application.
        browser = pw.chromium.launch(executable_path=args.chromium, args=common)
        ctx, page = new_page(browser)
        login(page, "provider", "09000002001")
        page.goto(base + "/#/provider/check-in")
        panel = page.locator("pertime-check-in-panel")
        businesses = panel.get_by_label("کسب‌وکار")
        expect(businesses.locator("option")).to_have_count(2)
        bid = businesses.locator("option").nth(1).get_attribute("value")
        assert bid
        login(page, "customer", "09000001001")
        page.goto(base + "/#/customer/check-in?businessId=" + bid)
        panel = page.locator("pertime-check-in-panel")
        expect(panel.get_by_label("کسب‌وکار")).to_have_value(bid)
        panel.get_by_role("button", name="ایجاد کد پذیرش").click()
        image = panel.locator("img.qr")
        expect(image).to_be_visible()
        camera_file(path/"check-in.y4m", page, image)
        qr_code = panel.locator(".code").inner_text()
        assert re.fullmatch(r"pertime:v1:[A-Za-z0-9_-]{43}", qr_code)
        camera_file(path/"blank.y4m", page, None)
        ctx.close();browser.close()

        # Scan from the actual virtual camera and use the real API. No manual code
        # entry is used to get the first receipt.
        browser = launch_camera(pw, path/"check-in.y4m")
        ctx, page = new_page(browser)
        login(page, "provider", "09000002001")
        page.goto(base + "/#/provider/check-in?businessId=" + bid)
        panel = page.locator("pertime-check-in-panel")
        expect(panel.get_by_label("کسب‌وکار")).to_have_value(bid)
        assert page.evaluate("window.__testCameraTracks.length") == 0
        panel.get_by_role("button", name="اسکن با دوربین").click()
        try:
            expect(panel.get_by_role("heading", name="پذیرش تأیید شد")).to_be_visible(timeout=45000)
        except AssertionError:
            # Metadata only (no frame, opaque code or account data).
            print("Virtual camera diagnostic:", page.evaluate("""() => {
              const video=document.querySelector('pertime-check-in-panel video');
              const metadata={tracks:window.__testCameraTracks.map(t=>({state:t.readyState,settings:{width:t.getSettings().width,height:t.getSettings().height}})), width:video?.videoWidth,height:video?.videoHeight, paused:video?.paused, time:video?.currentTime,ready:video?.readyState};
              if(video?.videoWidth){const c=document.createElement('canvas');c.width=video.videoWidth;c.height=video.videoHeight;const x=c.getContext('2d');x.drawImage(video,0,0);const rgba=x.getImageData(0,0,c.width,c.height).data;let dark=0;for(let i=0;i<rgba.length;i+=4) if(rgba[i]<80&&rgba[i+1]<80&&rgba[i+2]<80)dark++;metadata.dark=dark;}
              return metadata;
            }"""),flush=True)
            raise
        assert_capture_stopped(page)
        # Same opaque QR rejected on replay by actual server.
        manual = panel.get_by_label("ورود دستی کد")
        manual.fill(qr_code)
        panel.get_by_role("button", name="تأیید پذیرش").click()
        expect(panel.get_by_role("alert")).to_contain_text("کد نامعتبر")
        expect(panel.get_by_role("heading", name="پذیرش تأیید شد")).to_have_count(0)
        del qr_code
        ctx.close();browser.close()
        print("Virtual camera check-in: real video decode, receipt, stopped capture and replay denial passed.")

        # Capture starts only on click; cancel and route navigation release native
        # tracks. A blank virtual stream cannot accidentally submit a code.
        browser = launch_camera(pw, path/"blank.y4m")
        ctx, page = new_page(browser)
        login(page, "provider", "09000002001")
        page.goto(base + "/#/provider/check-in?businessId=" + bid)
        panel = page.locator("pertime-check-in-panel")
        expect(panel.get_by_label("کسب‌وکار")).to_have_value(bid)
        assert page.evaluate("window.__testCameraTracks.length") == 0
        panel.get_by_role("button", name="اسکن با دوربین").click()
        page.wait_for_function("window.__testCameraTracks.some(t=>t.readyState==='live')")
        panel.get_by_role("button", name="بستن دوربین").click()
        assert_capture_stopped(page)
        panel.get_by_role("button", name="اسکن با دوربین").click()
        page.wait_for_function("window.__testCameraTracks.some(t=>t.readyState==='live')")
        page.locator("pertime-check-in-panel pertime-mobile-page-header a").first.click()
        assert_capture_stopped(page)
        ctx.close();browser.close()
        print("Virtual camera cancel and navigation: real native media tracks released.")

        # Deny camera access using Chromium's native permission controller (not a
        # mock of getUserMedia). The manual path must remain usable, with no track.
        browser = launch_camera(pw, path/"blank.y4m", permit=False)
        ctx, page = new_page(browser)
        session = browser.new_browser_cdp_session()
        ids = session.send("Target.getBrowserContexts")["browserContextIds"]
        assert len(ids) == 1
        session.send("Browser.setPermission", {"permission":{"name":"camera"},
            "setting":"denied","origin":base,"browserContextId":ids[0]})
        login(page, "provider", "09000002001")
        page.goto(base + "/#/provider/check-in?businessId=" + bid)
        panel = page.locator("pertime-check-in-panel")
        expect(panel.get_by_label("کسب‌وکار")).to_have_value(bid)
        assert page.evaluate("navigator.permissions.query({name:'camera'}).then(p=>p.state)") == "denied"
        panel.get_by_role("button", name="اسکن با دوربین").click()
        expect(panel.get_by_role("alert")).to_contain_text("دوربین در دسترس نیست")
        expect(panel.get_by_label("ورود دستی کد")).to_be_enabled()
        assert page.evaluate("window.__testCameraTracks.length") == 0
        ctx.close();browser.close()
        print("Virtual camera permission denial: real Chromium permission and manual fallback passed.")

    # Issue membership invitation using provider account and its real QR image.
    browser = pw.chromium.launch(executable_path=args.chromium, args=common)
    ctx, page = new_page(browser)
    login(page, "provider", "09000002001")
    page.goto(base + "/#/provider/relationships")
    panel=page.locator("pertime-consent-panel")
    business=panel.get_by_label("کسب‌وکار")
    expect(business.locator("option")).to_have_count(2)
    bid=business.locator("option").nth(1).get_attribute("value")
    assert bid
    expect(business).to_have_value(bid)
    panel.get_by_role("button", name="ایجاد کد دعوت QR").click()
    image=panel.locator("img.invite-qr-image")
    expect(image).to_be_visible()
    camera_file(path/"invitation.y4m", page, image)
    ctx.close();browser.close()

    browser = launch_camera(pw, path/"invitation.y4m")
    ctx, page = new_page(browser)
    login(page, "customer", "09000001954")
    page.goto(base + "/#/customer/relationships")
    panel=page.locator("pertime-consent-panel")
    submit=panel.get_by_role("button", name="ثبت درخواست با کد دعوت")
    expect(submit).to_be_disabled()
    assert page.evaluate("window.__testCameraTracks.length") == 0
    posts=[]
    page.on("request", lambda r: posts.append(r.url) if r.method=="POST" else None)
    panel.get_by_role("button", name="اسکن دعوت QR").click()
    try:
        expect(submit).to_be_enabled(timeout=60000)
    except AssertionError:
        print("Invitation camera diagnostic:",page.evaluate("""() => {
          const v=document.querySelector('pertime-consent-panel video');
          return {tracks:window.__testCameraTracks.map(t=>t.readyState),
            width:v?.videoWidth,height:v?.videoHeight,time:v?.currentTime,
            paused:v?.paused,ready:v?.readyState};
        }"""),flush=True)
        raise
    assert_capture_stopped(page)
    assert not posts, "Scanning invitation must not write an API record"
    expect(panel.locator("article.request-card")).to_have_count(0)
    submit.click()
    expect(panel.get_by_role("status").filter(has_text="درخواست ارتباط ثبت شد")).to_be_visible()
    card=panel.locator("article.request-card")
    expect(card).to_have_count(1)
    expect(card).to_contain_text("در انتظار تأیید")
    card.get_by_role("button", name="پذیرش درخواست").click()
    card.get_by_role("button", name="تأیید انتخاب").click()
    expect(card).to_contain_text("تأیید شده")
    ctx.close();browser.close()
    print("Virtual camera membership: real decode, no write on scan, explicit registration and consent passed.")


    # A deterministic valid-shaped image reproduces the pinned ZXing detector
    # failure in the unit corpus. Its payload is deliberately NOT issued by the
    # server: this exercises recovery on actual video, without manufacturing
    # a successful grant or bypassing the authoritative invitation API.
    opaque = base64.urlsafe_b64encode(hashlib.sha256(b"qr-synthetic-3").digest()).decode().rstrip("=")
    unissued = "pertime:invite:v1:" + opaque
    web = Path(__file__).resolve().parents[2] / "web"
    encoded = subprocess.check_output(
        ["node", "-e", "require('qrcode').toDataURL(require('fs').readFileSync(0,'utf8'),{width:280,margin:2,errorCorrectionLevel:'M'}).then(x=>process.stdout.write(x))"],
        cwd=web, input=unissued, text=True)
    browser = pw.chromium.launch(executable_path=args.chromium,args=common)
    ctx,page=new_page(browser)
    page.set_content('<img id="synthetic-aligned" src="'+encoded+'">')
    camera_file(path/"detector-edge.y4m",page,page.locator("#synthetic-aligned"))
    ctx.close();browser.close()
    del encoded
    browser=launch_camera(pw,path/"detector-edge.y4m")
    ctx,page=new_page(browser)
    login(page,"customer","09000001955")
    page.goto(base+"/#/customer/relationships")
    panel=page.locator("pertime-consent-panel")
    submit=panel.get_by_role("button",name="ثبت درخواست با کد دعوت")
    expect(submit).to_be_disabled()
    scan=panel.get_by_role("button",name="اسکن دعوت QR")
    expect(scan).to_be_enabled()
    before=panel.locator("article.request-card").count()
    posts=[]
    page.on("request",lambda r:posts.append(r.url) if r.method=="POST" else None)
    scan.click()
    expect(submit).to_be_enabled(timeout=45000)
    assert panel.get_by_label("کد دعوت کسب‌وکار").input_value()==unissued
    assert_capture_stopped(page)
    assert not posts,"Reading an unissued image must not write an API record"
    submit.click()
    expect(panel.get_by_role("alert")).to_contain_text("کد دعوت نامعتبر")
    expect(panel.locator("article.request-card")).to_have_count(before)
    ctx.close();browser.close()
    print("Virtual camera detector edge: aligned decode, stopped capture, explicit submission and rejection of unissued code passed.")
