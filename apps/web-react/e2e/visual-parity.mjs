import { chromium } from "playwright";
import assert from "node:assert/strict";
import { mkdir } from "node:fs/promises";
const base = process.env.PERTIME_TEST_URL || "http://127.0.0.1:4200";
assert.match(base, /^http:\/\/127\.0\.0\.1:\d+$/);
const output =
  process.env.PERTIME_TEST_ARTIFACTS || "/tmp/pertime-visual-browser";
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
const ctx = await browser.newContext({
  viewport: { width: 390, height: 844 },
  locale: "fa-IR",
  timezoneId: "Asia/Tehran",
  serviceWorkers: "block",
});
let external = 0;
await ctx.route("**/*", (route) => {
  if (
    route.request().url().startsWith(base) ||
    route.request().url().startsWith("data:")
  )
    return route.continue();
  external++;
  return route.abort();
});
const page = await ctx.newPage();
page.setDefaultTimeout(45000);
const errors = [];
page.on("pageerror", (e) => errors.push(e.message));
const go = (p) => page.goto(`${base}/#${p}`);
const visible = (l) => l.waitFor({ state: "visible" });
const api = async (role, path) => {
  let r = await ctx.request.get(`${base}/api/v1/operations${path}`, {
    headers: { "X-PerTime-Panel": role },
  });
  assert.equal(r.status(), 200);
  return r.json();
};
async function geometry(width, path, ready, name) {
  await page.setViewportSize({ width, height: width === 1280 ? 900 : 844 });
  await go(path);
  await visible(page.locator(ready).first());
  await page.evaluate(() => document.fonts.ready);
  assert.equal(
    await page.evaluate(
      () => document.documentElement.scrollWidth <= window.innerWidth,
    ),
    true,
    `${name} ${width} horizontal overflow`,
  );
  assert.equal(await page.locator("html").getAttribute("dir"), "rtl");
  await page.screenshot({
    path: `${output}/${name}-${width}.png`,
    fullPage: true,
  });
}
try {
  await go("/login/customer");
  await page.getByLabel("شماره موبایل").fill("09000004001");
  let req = page.waitForResponse(
    (r) =>
      r.url().endsWith("/identity/otp/request") &&
      r.request().method() === "POST",
  );
  await page.getByRole("button", { name: "دریافت کد ورود" }).click();
  let challenge = await (await req).json();
  assert.match(challenge.testCode, /^\d{4}$/);
  await page.getByLabel("کد چهار رقمی").fill(challenge.testCode);
  await page.getByRole("button", { name: "تأیید و ورود" }).click();
  await page.waitForURL("**/#/customer");
  await visible(page.locator(".weekly-ring"));
  if (await page.getByRole("button", { name: "بستن راهنما" }).count())
    await page.getByRole("button", { name: "بستن راهنما" }).click();
  const recurring = await api("customer", "/customer/recurring");
  const recent = await api("customer", "/customer/bookings/recent?page=1");
  assert.equal(await page.locator(".recent-item").count(), recent.items.length);
  assert.equal(
    await page
      .locator(".week-art")
      .evaluate((i) => i.complete && i.naturalWidth > 0),
    true,
  );
  await page.getByRole("button", { name: "مشاهده موعد امروز" }).click();
  assert.equal(
    await page
      .getByRole("button", { name: "مشاهده همه موعدها" })
      .getAttribute("aria-pressed"),
    "true",
  );
  await page.getByRole("button", { name: "مشاهده همه موعدها" }).click();
  for (const width of [320, 390, 1280])
    await geometry(width, "/customer", ".weekly-ring", "customer-home");
  await geometry(390, "/customer/businesses", ".explore-entry", "explore");
  await visible(
    page.locator(".explore-section-title").filter({ hasText: "عضویت‌های من" }),
  );
  await visible(
    page
      .locator(".explore-section-title")
      .filter({ hasText: "سایر کسب‌وکارها" }),
  );
  assert.equal(
    await page.locator(".explore-entry").first().getAttribute("data-member"),
    "true",
  );
  assert.equal(
    await page
      .locator(".explore-entry[data-member=false] img.explore-photo")
      .count(),
    0,
  );
  const member = page.locator(".explore-entry[data-member=true]").first();
  let bookmark = member.locator(".explore-bookmark");
  let old = await bookmark.getAttribute("aria-pressed");
  await bookmark.click();
  await page.waitForFunction(
    ([selector, value]) =>
      document.querySelector(selector)?.getAttribute("aria-pressed") !== value,
    [".explore-entry[data-member=true] .explore-bookmark", old],
  );
  await bookmark.click();
  await page.waitForFunction(
    ([selector, value]) =>
      document.querySelector(selector)?.getAttribute("aria-pressed") === value,
    [".explore-entry[data-member=true] .explore-bookmark", old],
  );
  let mute = member.locator(".explore-mute");
  old = await mute.getAttribute("aria-pressed");
  await mute.click();
  await page.waitForFunction(
    ([selector, value]) =>
      document.querySelector(selector)?.getAttribute("aria-pressed") !== value,
    [".explore-entry[data-member=true] .explore-mute", old],
  );
  await mute.click();
  await page.waitForFunction(
    ([selector, value]) =>
      document.querySelector(selector)?.getAttribute("aria-pressed") === value,
    [".explore-entry[data-member=true] .explore-mute", old],
  );
  for (const width of [320, 390, 1280])
    await geometry(width, "/customer/businesses", ".explore-entry", "explore");
  await page.getByLabel("جستجوی کسب‌وکار").fill("جستجوی ناموجود آزمایشی");
  await visible(page.getByText("کسب‌وکاری یافت نشد."));
  await page.getByLabel("جستجوی کسب‌وکار").fill("");
  await visible(page.locator(".explore-entry").first());
  assert.ok(
    process.env.PERTIME_TEST_ADMIN && process.env.PERTIME_TEST_ADMIN_PASSWORD,
  );
  await go("/login/admin");
  await page.getByLabel("نام کاربری").fill(process.env.PERTIME_TEST_ADMIN);
  await page
    .getByLabel("گذرواژه")
    .fill(process.env.PERTIME_TEST_ADMIN_PASSWORD);
  await page.getByRole("button", { name: "ورود به پنل" }).click();
  await page.waitForURL("**/#/admin");
  await visible(page.locator(".dashboard-metric").first());
  const summary = await api("admin", "/admin/summary");
  assert.equal(await page.locator(".dashboard-metric").count(), 4);
  assert.equal(
    await page
      .locator(".dashboard-metric[data-metric=bookings] strong")
      .innerText(),
    new Intl.NumberFormat("fa-IR").format(summary.bookings),
  );
  assert.equal(
    await page.locator(".dashboard-city-row").count(),
    summary.cities.length,
  );
  await page.getByText("مشاهده اعداد نمودار").click();
  assert.equal(
    await page.locator(".dashboard-chart-details tbody tr").count(),
    summary.series.length,
  );
  await page.getByText("مشاهده اعداد نمودار").click();
  for (const width of [320, 390, 1280])
    await geometry(width, "/admin", ".dashboard-metric", "admin");
  const nav = page.getByRole("navigation", { name: "منوی مدیریت" });
  assert.equal(await nav.locator(".admin-nav-group").count(), 4);
  assert.equal(await nav.getByRole("link").count(), 14);
  const search = page.getByLabel("جستجوی منو");
  await search.fill("كيف پول");
  assert.equal(await nav.getByRole("link").count(), 1);
  assert.equal(await nav.getByRole("link").innerText(), "کیف پول پیامکی");
  await search.fill("ناموجود آزمایشی");
  await visible(page.getByText("نتیجه‌ای یافت نشد."));
  await page.getByRole("button", { name: "پاک کردن جستجو" }).click();
  assert.equal(await nav.getByRole("link").count(), 14);
  await page.setViewportSize({ width: 320, height: 844 });
  const toggle = page.getByRole("button", { name: "منو" });
  await toggle.click();
  const dialog = page.getByRole("dialog", { name: "ناوبری مدیریت" });
  await visible(dialog);
  await page.waitForFunction(
    () => document.activeElement?.getAttribute("aria-label") === "جستجوی منو",
  );
  await page.screenshot({ path: `${output}/admin-nav-320.png` });
  await search.fill("فیلد");
  await nav.getByRole("link", { name: "فیلدهای اختصاصی" }).click();
  await page.waitForURL("**/#/admin/fields");
  await visible(
    page.getByRole("heading", { name: "فیلدهای اختصاصی", exact: true }),
  );
  assert.equal(await toggle.getAttribute("aria-expanded"), "false");
  await toggle.click();
  await page.keyboard.press("Escape");
  await page.waitForFunction(
    () => document.activeElement?.getAttribute("aria-label") === "منو",
  );
  assert.equal(await toggle.getAttribute("aria-expanded"), "false");
  await page.getByLabel("جستجو", { exact: true }).fill("ناموجود آزمایشی");
  await visible(page.getByText("موردی برای نمایش وجود ندارد."));
  await geometry(320, "/admin/fields", ".admin-form", "admin-fields");
  for (const [path, title] of [
    ["users", "مشتریان"],
    ["businesses", "کسب‌وکارها"],
    ["categories", "دسته‌بندی‌ها"],
    ["services", "خدمات"],
    ["visits", "مراجعات"],
    ["bookings", "نوبت‌ها"],
    ["notifications", "اعلان‌ها"],
    ["settings", "تنظیمات یادآوری"],
    ["subscriptions", "اشتراک و پلن‌ها"],
    ["wallets", "کیف پول پیامکی"],
    ["financial-report", "گزارش مالی و پیامک"],
    ["support", "پشتیبانی"],
  ]) {
    await go("/admin/" + path);
    await visible(page.locator("main h1").first());
    assert.equal(
      await page.locator(".admin-header-context strong").innerText(),
      title,
    );
    assert.ok(
      await page.evaluate(
        () => document.documentElement.scrollWidth <= window.innerWidth,
      ),
      path + " 320px overflow",
    );
  }
  await go("/admin/services");
  const services = await api("admin", "/admin/services");
  const service = services.find((s) => s.editable);
  assert.ok(service, "Expected a current synthetic service");
  const row = page
    .locator("tbody tr")
    .filter({ hasText: service.name })
    .filter({ hasText: service.detail })
    .first();
  await row.getByRole("button", { name: "ویرایش" }).click();
  const oldInterval = Number(service.status);
  const oldUnit = service.recurrenceUnit;
  await page.getByLabel("واحد تناوب").selectOption("month");
  await page.getByLabel("مقدار تناوب").fill("3");
  let saved = page.waitForResponse(
    (r) =>
      r.url().endsWith("/admin/services/" + service.id) &&
      r.request().method() === "POST",
  );
  await page.getByRole("button", { name: "ذخیره" }).click();
  assert.equal((await saved).status(), 200);
  let reread = (await api("admin", "/admin/services")).find(
    (s) => s.id === service.id,
  );
  assert.equal(reread.recurrenceUnit, "month");
  assert.equal(Number(reread.status), 3);
  await row.getByRole("button", { name: "ویرایش" }).click();
  await page.getByLabel("واحد تناوب").selectOption(oldUnit);
  await page.getByLabel("مقدار تناوب").fill(String(oldInterval));
  saved = page.waitForResponse(
    (r) =>
      r.url().endsWith("/admin/services/" + service.id) &&
      r.request().method() === "POST",
  );
  await page.getByRole("button", { name: "ذخیره" }).click();
  assert.equal((await saved).status(), 200);
  reread = (await api("admin", "/admin/services")).find(
    (s) => s.id === service.id,
  );
  assert.equal(reread.recurrenceUnit, oldUnit);
  assert.equal(Number(reread.status), oldInterval);
  await go("/customer/profile");
  await visible(page.getByRole("button", { name: "خروج از حساب" }));
  await page.getByRole("button", { name: "خروج از حساب" }).click();
  await page.waitForURL("**/#/login/customer");
  await page.getByLabel("شماره موبایل").fill("09000004006");
  req = page.waitForResponse(
    (r) =>
      r.url().endsWith("/identity/otp/request") &&
      r.request().method() === "POST",
  );
  await page.getByRole("button", { name: "دریافت کد ورود" }).click();
  challenge = await (await req).json();
  await page.getByLabel("کد چهار رقمی").fill(challenge.testCode);
  await page.getByRole("button", { name: "تأیید و ورود" }).click();
  await page.waitForURL("**/#/customer");
  await visible(page.locator(".recent-item").first());
  if (await page.getByRole("button", { name: "بستن راهنما" }).count())
    await page.getByRole("button", { name: "بستن راهنما" }).click();
  const populated = await api("customer", "/customer/bookings/recent?page=1");
  assert.ok(populated.items.length > 0);
  assert.equal(
    await page.locator(".recent-item").count(),
    populated.items.length,
  );
  assert.equal(
    await page.locator(".recent-item strong").first().innerText(),
    populated.items[0].serviceName,
  );
  await geometry(390, "/customer", ".recent-item", "customer-home-populated");
  assert.deepEqual(errors, []);
  assert.equal(external, 0);
  console.log(
    "PASS actual synthetic customer home/recent, explore member-first, bookmark/mute/search, admin truthful chart and metrics, RTL 320/390/1280 screenshots; no external traffic.",
  );
} finally {
  await browser.close();
}
