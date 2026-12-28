import { chromium } from "playwright";
import assert from "node:assert/strict";
import { mkdir } from "node:fs/promises";
const base = process.env.PERTIME_TEST_URL || "http://127.0.0.1:4200";
assert.match(
  base,
  /^http:\/\/127\.0\.0\.1:\d+$/,
  "Requires dedicated synthetic loopback fixture",
);
const output =
  process.env.PERTIME_TEST_ARTIFACTS || "/tmp/pertime-activity-browser";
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
page.setDefaultTimeout(45000);
const errors = [];
page.on("pageerror", (e) => errors.push(e.message));
await context.route("https://tile.openstreetmap.org/**", (route) =>
  route.abort(),
);
const go = (path) => page.goto(`${base}/#${path}`);
const visible = (locator) =>
  locator.waitFor({ state: "visible", timeout: 45000 });
const api = async (role, path) => {
  const response = await context.request.get(
    `${base}/api/v1/operations${path}`,
    { headers: { "X-PerTime-Panel": role } },
  );
  assert.equal(response.status(), 200, path);
  return response.json();
};
async function write(path, button, status = 200) {
  const done = page.waitForResponse(
    (r) => r.url().endsWith(path) && r.request().method() === "POST",
  );
  await button.click();
  assert.equal((await done).status(), status, path);
}
try {
  await go("/login/provider");
  await page
    .getByLabel("شماره موبایل")
    .fill(process.env.PERTIME_TEST_PROVIDER || "09000005001");
  const otp = page.waitForResponse(
    (r) =>
      r.url().endsWith("/api/v1/identity/otp/request") &&
      r.request().method() === "POST",
  );
  await page.getByRole("button", { name: "دریافت کد ورود" }).click();
  const challenge = await (await otp).json();
  const code = page.getByLabel("کد چهار رقمی");
  await visible(code);
  assert.equal(await code.inputValue(), challenge.testCode);
  await page.getByRole("button", { name: "تأیید و ورود" }).click();
  await page.waitForURL("**/#/provider");
  const closeGuide = page.getByRole("button", { name: "بستن راهنما" });
  if (await closeGuide.isVisible()) await closeGuide.click();
  const [business] = await api("provider", "/provider/businesses");
  const categories = await api("provider", "/provider/categories");
  const current = categories.find((c) => c.id === business.categoryId),
    target = categories.find((c) => c.id !== current.id);
  assert.ok(current && target);
  const path = `/provider/businesses/${business.id}`;
  const old = await api("provider", path + "/service-catalog");
  assert.ok(
    old.length && old.every((s) => s.categoryId === current.id && s.isActive),
  );
  await go(`/provider/category?businessId=${business.id}`);
  const currentBtn = page.getByRole("button", {
    name: `${current.name} انتخاب فعلی`,
  });
  await visible(currentBtn);
  assert.equal(await currentBtn.getAttribute("aria-pressed"), "true");
  const targetBtn = page.getByRole("button", {
    name: `${target.name} انتخاب فعالیت`,
  });
  await visible(targetBtn);
  assert.equal(await targetBtn.getAttribute("aria-pressed"), "false");
  await page.screenshot({
    path: output + "/activity-current.png",
    fullPage: true,
  });
  await targetBtn.click();
  const modal = page.getByRole("dialog", { name: "تغییر فعالیت کسب‌وکار" });
  await visible(modal);
  const save = modal.getByRole("button", { name: "ذخیره دسته‌بندی" });
  assert.ok(await save.isDisabled());
  await page.screenshot({
    path: output + "/activity-conflict-sheet.png",
    fullPage: true,
  });
  for (const service of old) {
    const row = modal
      .locator(".provider-conflict-row")
      .filter({ hasText: service.name });
    await write(
      path + `/services/${service.id}/active`,
      row.getByRole("button", { name: "غیرفعال‌سازی" }),
      204,
    );
    await visible(row.getByRole("button", { name: "فعال‌سازی" }));
  }
  await write(path + "/category", save, 204);
  await modal.waitFor({ state: "hidden" });
  await visible(
    page.getByRole("button", { name: `${target.name} انتخاب فعلی` }),
  );
  await page.getByRole("link", { name: "مدیریت خدمات" }).click();
  await visible(page.getByRole("button", { name: "افزودن خدمت" }));
  for (const service of old) {
    const row = page.locator(`[data-service-id="${service.id}"]`);
    await visible(row);
    assert.ok(
      await row
        .getByRole("button", { name: "ویرایش", exact: true })
        .isDisabled(),
    );
    assert.ok(
      await row
        .getByRole("button", { name: "فعال کردن", exact: true })
        .isDisabled(),
    );
  }
  await page.getByLabel("عنوان خدمت").fill(old[0].name);
  await page.getByLabel("واحد دوره مراجعه").selectOption("month");
  await page.getByRole("button", { name: "فاصله مراجعه", exact: true }).click();
  let picker = page.getByRole("dialog", { name: "فاصله مراجعه", exact: true });
  await visible(picker);
  await picker.getByLabel("فاصله مراجعه - انتخاب").selectOption("3");
  await picker.getByRole("button", { name: "تأیید انتخاب" }).click();
  await page
    .getByRole("button", {
      name: "مدت انجام خدمت (مستقل از دوره مراجعه)",
      exact: true,
    })
    .click();
  picker = page.getByRole("dialog", {
    name: "مدت انجام خدمت (مستقل از دوره مراجعه)",
    exact: true,
  });
  await visible(picker);
  await picker
    .getByLabel("مدت انجام خدمت (مستقل از دوره مراجعه) - انتخاب")
    .selectOption("45");
  await page.screenshot({
    path: output + "/duration-scroll-picker.png",
    fullPage: true,
  });
  await picker.getByRole("button", { name: "تأیید انتخاب" }).click();
  await write(
    path + "/services",
    page.getByRole("button", { name: "افزودن خدمت", exact: true }),
  );
  const catalog = await api("provider", path + "/service-catalog"),
    newService = catalog.find((s) => s.categoryId === target.id);
  assert.ok(newService);
  assert.equal(newService.name, old[0].name);
  assert.equal(newService.durationMinutes, 45);
  assert.equal(newService.intervalDays, 3);
  assert.equal(newService.recurrenceUnit, "month");
  assert.ok(
    old.every((s) =>
      catalog.some(
        (x) => x.id === s.id && x.categoryId === current.id && !x.isActive,
      ),
    ),
  );
  await page.screenshot({
    path: output + "/activity-services.png",
    fullPage: true,
  });
  await page.setViewportSize({ width: 320, height: 780 });
  assert.ok(
    await page.evaluate(
      () => document.documentElement.scrollWidth <= window.innerWidth,
    ),
  );
  await page.getByRole("link", { name: "بازگشت" }).click();
  await page.waitForURL("**/#/provider/category?businessId=" + business.id);
  await visible(
    page.getByRole("button", { name: `${target.name} انتخاب فعلی` }),
  );
  assert.ok(
    await page.evaluate(
      () => document.documentElement.scrollWidth <= window.innerWidth,
    ),
  );
  await page.screenshot({
    path: output + "/activity-mobile-320.png",
    fullPage: true,
  });
  assert.deepEqual(errors, []);
  console.log(
    "PASS activity browser current selection, explicit old services disabled, modal guarded save, old catalog immutable, Persian single scroll duration/recurrence, persisted new service, direct back and 320/400px",
  );
} catch (e) {
  await page
    .screenshot({ path: output + "/activity-failure.png", fullPage: true })
    .catch(() => {});
  console.error(
    await page
      .locator("body")
      .innerText()
      .catch(() => ""),
  );
  throw e;
} finally {
  await browser.close();
}
