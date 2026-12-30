import { chromium } from "playwright";
import assert from "node:assert/strict";
import { mkdtemp, writeFile, rm } from "node:fs/promises";
import { tmpdir } from "node:os";
import { join } from "node:path";

const base = process.env.PERTIME_TEST_URL || "http://127.0.0.1:4200";
assert.match(base, /^http:\/\/127\.0\.0\.1:\d+$/);
const dir = await mkdtemp(join(tmpdir(), "pertime-camera-"));
const common = [
  "--no-sandbox",
  "--single-process",
  "--disable-gpu",
  "--disable-dev-shm-usage",
];
let browser;
async function open(file) {
  browser = await chromium.launch({
    executablePath: process.env.CHROMIUM_EXECUTABLE || undefined,
    headless: true,
    args: [
      ...common,
      ...(file
        ? [
            "--use-fake-device-for-media-stream",
            "--use-fake-ui-for-media-stream",
            "--use-file-for-fake-video-capture=" + file,
          ]
        : []),
    ],
  });
  const context = await browser.newContext({
    viewport: { width: 390, height: 844 },
    locale: "fa-IR",
    timezoneId: "Asia/Tehran",
    serviceWorkers: "block",
  });
  await context.addInitScript(() => {
    const tracks = [];
    Object.defineProperty(window, "__cameraTracks", { value: tracks });
    const get = MediaDevices.prototype.getUserMedia;
    MediaDevices.prototype.getUserMedia = async function (...args) {
      const stream = await get.apply(this, args);
      tracks.push(...stream.getTracks());
      return stream;
    };
  });
  await context.route("**/*", (route) =>
    route
      .request()
      .url()
      .startsWith(base + "/") || route.request().url().startsWith("data:")
      ? route.continue()
      : route.abort(),
  );
  const page = await context.newPage();
  page.setDefaultTimeout(45000);
  return { context, page };
}
const go = (page, path) => page.goto(base + "/#" + path);
async function login(page, role, mobile) {
  await go(page, "/login/" + role);
  await page.getByLabel("شماره موبایل").fill(mobile);
  const response = page.waitForResponse(
    (r) =>
      r.url().endsWith("/identity/otp/request") &&
      r.request().method() === "POST",
  );
  await page.getByRole("button", { name: "دریافت کد ورود" }).click();
  const challenge = await (await response).json();
  assert.ok(/^\d{4}$/.test(challenge.testCode));
  await page.getByLabel("کد چهار رقمی").fill(challenge.testCode);
  await page.getByRole("button", { name: "تأیید و ورود" }).click();
  await page.waitForURL("**/#/" + role);
  const guide = page.getByRole("button", { name: "بستن راهنما" });
  if (await guide.count()) await guide.click();
}
async function api(context, role, path, expected = 200) {
  const response = await context.request.get(
    base + "/api/v1/operations" + path,
    { headers: { "X-PerTime-Panel": role } },
  );
  assert.equal(response.status(), expected);
  return expected === 200 ? response.json() : null;
}
async function frame(page, path) {
  const qr = page.getByAltText("کد QR یک‌بارمصرف");
  await qr.waitFor();
  const luminance = await qr.evaluate(async (img) => {
    await img.decode();
    const canvas = document.createElement("canvas");
    canvas.width = 640;
    canvas.height = 480;
    const ctx = canvas.getContext("2d");
    ctx.fillStyle = "#fff";
    ctx.fillRect(0, 0, 640, 480);
    ctx.imageSmoothingEnabled = false;
    ctx.drawImage(img, 160, 80, 320, 320);
    const rgba = ctx.getImageData(0, 0, 640, 480).data;
    const y = new Uint8Array(640 * 480);
    for (let i = 0; i < y.length; i++)
      y[i] = Math.round(16 + (rgba[i * 4] * 219) / 255);
    let s = "";
    for (let i = 0; i < y.length; i += 4096)
      s += String.fromCharCode(...y.subarray(i, i + 4096));
    return btoa(s);
  });
  const y = Buffer.from(luminance, "base64");
  assert.equal(y.length, 640 * 480);
  const data = Buffer.concat([
    Buffer.from("FRAME\n"),
    y,
    Buffer.alloc((640 * 480) / 2, 128),
  ]);
  await writeFile(
    path,
    Buffer.concat([
      Buffer.from("YUV4MPEG2 W640 H480 F10:1 Ip A1:1 C420jpeg\n"),
      ...Array.from({ length: 10 }, () => data),
    ]),
  );
  await page.getByText("نمایش متن کد", { exact: true }).click();
  return page.locator(".qr-view code").innerText();
}
async function scan(page, label, code) {
  assert.equal(await page.evaluate(() => window.__cameraTracks.length), 0);
  await page.getByRole("button", { name: "اسکن QR" }).click();
  const input = page.getByLabel(label, { exact: true });
  await page.waitForFunction(
    ([selector, value]) => document.querySelector(selector)?.value === value,
    ["textarea", code],
    { timeout: 45000 },
  );
  assert.ok(
    (await input.inputValue()) === code,
    "actual decoded value did not match issued QR",
  );
  await page.waitForFunction(
    () =>
      window.__cameraTracks.length > 0 &&
      window.__cameraTracks.every((track) => track.readyState === "ended"),
  );
  assert.ok(
    await page.evaluate(
      () => document.documentElement.scrollWidth <= innerWidth + 1,
    ),
  );
}
async function post(page, path, button, status) {
  const response = page.waitForResponse(
    (r) => r.url().endsWith(path) && r.request().method() === "POST",
  );
  await button.click();
  const res = await response;
  assert.equal(res.status(), status);
  return status === 200 ? res.json() : null;
}
try {
  const checkFile = join(dir, "check.y4m"),
    inviteFile = join(dir, "invite.y4m");
  let { context, page } = await open();
  await login(page, "provider", "09000005001");
  const [business] = await api(context, "provider", "/provider/businesses");
  assert.ok(business);
  await login(page, "customer", "09000004001");
  assert.equal(
    (await api(context, "customer", "/customer/explore/" + business.id))
      .membershipState,
    "granted",
  );
  await go(page, "/customer/check-in");
  await page.getByLabel("کسب‌وکار").selectOption(String(business.id));
  await page.getByRole("button", { name: "ایجاد کد پذیرش" }).click();
  let code = await frame(page, checkFile);
  await browser.close();
  ({ context, page } = await open(checkFile));
  await login(page, "provider", "09000005001");
  await go(page, "/provider/check-in");
  await page.getByLabel("کسب‌وکار").selectOption(String(business.id));
  const checkPath = "/check-in/redeem",
    confirm = page.getByRole("button", { name: "تأیید پذیرش" });
  let writes = 0;
  page.on("request", (r) => {
    if (r.method() === "POST" && r.url().endsWith(checkPath)) writes++;
  });
  await scan(page, "کد پذیرش", code);
  assert.equal(writes, 0, "camera decode must not submit check-in");
  await post(page, checkPath, confirm, 200);
  await page.getByText(/پذیرش .* ثبت شد/).waitFor();
  assert.equal(writes, 1);
  await page.getByLabel("کد پذیرش", { exact: true }).fill(code);
  await post(page, checkPath, confirm, 404);
  await page.getByRole("alert").waitFor();
  assert.equal(await page.getByText(/پذیرش .* ثبت شد/).count(), 0);
  code = "";
  await browser.close();
  console.log(
    "PASS virtual camera check-in: actual decoded frame, explicit submit, stopped tracks, receipt and replay denial",
  );

  ({ context, page } = await open());
  await login(page, "provider", "09000005001");
  await go(page, "/provider/relationships?businessId=" + business.id);
  await page.getByRole("button", { name: "ایجاد کد دعوت یک‌بارمصرف" }).click();
  code = await frame(page, inviteFile);
  await browser.close();
  ({ context, page } = await open(inviteFile));
  await login(page, "customer", "09000004003");
  const profile = "/customer/explore/" + business.id;
  assert.equal((await api(context, "customer", profile)).membershipState, null);
  await go(page, "/customer/relationships");
  const invitePath = "/relationships/qr/redeem";
  writes = 0;
  page.on("request", (r) => {
    if (r.method() === "POST" && r.url().endsWith(invitePath)) writes++;
  });
  await scan(page, "کد دعوت", code);
  assert.equal(writes, 0);
  assert.equal((await api(context, "customer", profile)).membershipState, null);
  const invite = page.getByRole("button", { name: "ثبت درخواست دعوت" });
  const pending = await post(page, invitePath, invite, 200);
  assert.equal(pending.state, "pending");
  assert.equal(pending.direction, "provider");
  assert.equal(
    (await api(context, "customer", profile)).membershipState,
    "pending",
  );
  const article = page.locator(`[data-relationship-id="${pending.id}"]`);
  page.once("dialog", (d) => d.accept());
  await post(
    page,
    `/relationships/${pending.id}/decision`,
    article.getByRole("button", { name: "تأیید عضویت" }),
    200,
  );
  assert.equal(
    (await api(context, "customer", profile)).membershipState,
    "granted",
  );
  await page.getByLabel("کد دعوت", { exact: true }).fill(code);
  await post(page, invitePath, invite, 404);
  await page.getByRole("alert").waitFor();
  code = "";
  await browser.close();
  console.log(
    "PASS virtual camera membership: actual decode, no write on scan, explicit registration/consent, stopped tracks and replay denial",
  );
} catch (error) {
  // Avoid formatting Playwright errors that may include a QR/OTP value.
  console.error("Virtual camera acceptance failed:", error.name);
  process.exitCode = 1;
} finally {
  await browser?.close().catch(() => {});
  await rm(dir, { recursive: true, force: true });
}
