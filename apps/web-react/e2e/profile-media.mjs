import { chromium } from "playwright";
import assert from "node:assert/strict";
import { mkdir } from "node:fs/promises";

// Disposable synthetic SQLite/HTTP server only; map tiles are intercepted, never sent out.
const base = process.env.PERTIME_TEST_URL || "http://127.0.0.1:4200";
assert.match(base, /^http:\/\/127\.0\.0\.1:\d+$/);
const output =
  process.env.PERTIME_TEST_ARTIFACTS || "/tmp/pertime-profile-media-browser";
await mkdir(output, { recursive: true });
const browser = await chromium.launch({
  executablePath: process.env.CHROMIUM_EXECUTABLE || undefined,
  headless: true,
  args: [
    "--no-sandbox",
    ...(process.env.CHROMIUM_RESTRICTED === "1"
      ? ["--single-process", "--disable-gpu", "--disable-dev-shm-usage"]
      : []),
  ],
});
const context = await browser.newContext({
  viewport: { width: 400, height: 860 },
  locale: "fa-IR",
  timezoneId: "Asia/Tehran",
  serviceWorkers: "block",
});
const page = await context.newPage();
let tileRequests = 0;
await context.route("https://tile.openstreetmap.org/**", async (route) => {
  tileRequests++;
  // Small genuine PNG raster fixture (no live imagery / third-party request).
  await route.fulfill({
    contentType: "image/png",
    body: Buffer.from(
      "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAACklEQVR42mP8/x8AAusB9Wl6rYkAAAAASUVORK5CYII=",
      "base64",
    ),
  });
});
const errors = [];
page.on("pageerror", (error) => errors.push(error.message));
const go = (path) => page.goto(`${base}/#${path}`);
const status = (text) => page.getByRole("status").filter({ hasText: text });
async function login(role, mobile) {
  await go(`/login/${role}`);
  await page.getByLabel("شماره موبایل").fill(mobile);
  const request = page.waitForResponse(
    (response) =>
      response.url().endsWith("/api/v1/identity/otp/request") &&
      response.request().method() === "POST",
  );
  await page.getByRole("button", { name: "دریافت کد ورود" }).click();
  const challenge = await (await request).json();
  assert.match(challenge.testCode, /^\d{4}$/);
  const code = page.getByLabel("کد چهار رقمی");
  await code.waitFor();
  await code.fill(challenge.testCode);
  await page.getByRole("button", { name: "تأیید و ورود" }).click();
  await page.waitForURL(`**/#/${role}`);
  const guide = page.getByRole("button", { name: "بستن راهنما" });
  if (await guide.isVisible()) await guide.click();
}
async function api(role, path, expected = 200) {
  const response = await context.request.get(
    `${base}/api/v1/operations${path}`,
    { headers: { "X-PerTime-Panel": role } },
  );
  assert.equal(response.status(), expected, path);
  return response;
}
async function pickFile() {
  await page.getByRole("button", { name: "مدیریت تصویر کسب‌وکار" }).click();
  const chooser = page.waitForEvent("filechooser");
  await page
    .getByRole("dialog")
    .getByRole("button", { name: /انتخاب تصویر|ویرایش تصویر/ })
    .click();
  await (await chooser).setFiles("public/icons/pertime-192.png");
  await status("عکس کسب‌وکار ذخیره شد").waitFor();
}
try {
  await login("provider", "09000005001");
  const [business] = await (
    await api("provider", "/provider/businesses")
  ).json();
  const id = business.id;
  await go(`/provider/edit?businessId=${id}`);
  // A slow first query must not display a blank new-business form or wrong owner.
  const photo = page.getByRole("button", { name: "مدیریت تصویر کسب‌وکار" });
  await photo.waitFor();
  assert.equal(
    await page.getByLabel("نام کسب‌وکار").inputValue(),
    business.name,
  );
  const square = await photo.boundingBox();
  assert.ok(
    square &&
      Math.abs(square.width - 112) < 1 &&
      Math.abs(square.height - 112) < 1,
    JSON.stringify(square),
  );
  assert.equal(await page.locator("input[type=file]").isVisible(), false);
  assert.equal(tileRequests, 0, "OSM must not prefetch");
  assert.equal(
    await page.getByLabel(/عرض جغرافیایی|طول جغرافیایی|مختصات/).count(),
    0,
  );
  await pickFile();
  await photo.getByRole("img").waitFor();
  await api("provider", `/provider/businesses/${id}/photo`);
  await page.reload();
  await photo.getByRole("img").waitFor();
  await pickFile(); // replacement via second native chooser
  await photo.click();
  await page.getByRole("button", { name: "حذف تصویر", exact: true }).click();
  await page.getByRole("button", { name: "انصراف", exact: true }).click();
  await photo.getByRole("img").waitFor();
  await photo.click();
  await page.getByRole("button", { name: "حذف تصویر", exact: true }).click();
  await page.getByRole("button", { name: "تأیید حذف تصویر" }).click();
  await status("تصویر کسب‌وکار حذف شد").waitFor();
  await api("provider", `/provider/businesses/${id}/photo`, 404);
  await page.reload();
  await photo.waitFor();
  assert.equal(await photo.getByRole("img").count(), 0);
  await page.getByRole("button", { name: "نمایش نقشه ایران" }).click();
  await page.locator(".profile-map-tile").first().waitFor();
  await page.getByRole("button", { name: "انتخاب مرکز نقشه" }).click();
  await page
    .getByTestId("profile-location-status")
    .filter({ hasText: "موقعیت انتخاب شد" })
    .waitFor();
  await page.getByRole("button", { name: "ذخیره اطلاعات" }).click();
  await status("اطلاعات کسب‌وکار ذخیره شد").waitFor();
  const stored = await (
    await api("provider", `/provider/businesses/${id}/profile`)
  ).json();
  assert.equal(stored.latitude, 35.6892);
  assert.equal(stored.longitude, 51.389);
  assert.equal(
    await page.getByRole("link", { name: "انتخاب دسته‌بندی و خدمات" }).count(),
    0,
  );
  await page.screenshot({
    path: `${output}/provider-map-and-photo.png`,
    fullPage: true,
  });
  await page.reload();
  await page
    .getByTestId("profile-location-status")
    .filter({ hasText: "موقعیت انتخاب شد" })
    .waitFor();
  await page.getByRole("button", { name: "پاک کردن موقعیت" }).click();
  await page.getByRole("button", { name: "ذخیره اطلاعات" }).click();
  await status("اطلاعات کسب‌وکار ذخیره شد").waitFor();
  const cleared = await (
    await api("provider", `/provider/businesses/${id}/profile`)
  ).json();
  assert.equal(cleared.latitude, null);
  assert.equal(cleared.longitude, null);
  for (const width of [400, 320]) {
    await page.setViewportSize({ width, height: 860 });
    assert.ok(
      await page.evaluate(
        () => document.documentElement.scrollWidth <= window.innerWidth,
      ),
    );
    await page.screenshot({
      path: `${output}/provider-edit-${width}.png`,
      fullPage: true,
    });
  }
  assert.ok(tileRequests > 0);
  assert.deepEqual(errors, []);
  console.log(
    "Profile media/browser: square hidden native chooser, replace/cancel/remove/reload, OSM opt-in, map-only save/clear, no onboarding redirect and 320/400px passed.",
  );
} finally {
  await browser.close();
}
