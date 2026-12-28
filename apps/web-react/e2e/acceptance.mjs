import { chromium } from "playwright";
import assert from "node:assert/strict";
import { toJalaali } from "jalaali-js";
import { mkdir } from "node:fs/promises";
const base = process.env.PERTIME_TEST_URL || "http://127.0.0.1:4200";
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
  viewport: { width: 400, height: 860 },
  locale: "fa-IR",
  timezoneId: "Asia/Tehran",
});
await ctx.route("https://tile.openstreetmap.org/**", (route) => route.fulfill({ contentType: "image/png", body: Buffer.from("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAACklEQVR42mP8/x8AAusB9Wl6rYkAAAAASUVORK5CYII=", "base64") }));
const page = await ctx.newPage();
page.setDefaultTimeout(45000);
const errors = [];
page.on("pageerror", (e) => errors.push(e.message));
const output =
  process.env.PERTIME_TEST_ARTIFACTS || "/tmp/pertime-react-browser";
await mkdir(output, { recursive: true });
const assertVisible = async (locator) => {
  await locator.waitFor({ state: "visible", timeout: 45000 });
};
async function go(path) {
  await page.goto(base + "/#" + path);
}
async function phoneLogin(role, phone) {
  await go("/login/" + role);
  await page.getByLabel("شماره موبایل").fill(phone);
  const response = page.waitForResponse(
    (response) =>
      response.url().endsWith("/api/v1/identity/otp/request") &&
      response.request().method() === "POST",
  );
  await page.getByRole("button", { name: "دریافت کد ورود" }).click();
  const challenge = await (await response).json();
  assert.ok(
    /^\d{4}$/.test(challenge.testCode),
    "Disposable fixture OTP missing",
  );
  const code = page.getByLabel("کد چهار رقمی");
  await assertVisible(code);
  assert.equal(
    await code.inputValue(),
    challenge.testCode,
    "Fixture OTP guarded autofill",
  );
  await code.fill("00000".slice(0, 3));
  assert.equal(await code.inputValue(), "000");
  await code.fill(challenge.testCode);
  await page.getByRole("button", { name: "تأیید و ورود" }).click();
  await page.waitForURL("**/#/" + role);
  await assertVisible(page.locator(".bottom-nav"));
}
async function api(role, path) {
  const result = await ctx.request.get(base + "/api/v1/operations" + path, {
    headers: { "X-PerTime-Panel": role },
  });
  assert.equal(result.status(), 200, `${path}: ${result.status()}`);
  return result.json();
}
try {
  await phoneLogin(
    "customer",
    process.env.PERTIME_TEST_CUSTOMER || "09000004001",
  );
  await assertVisible(
    page.getByRole("heading", { name: "شروع کار با پرتایم" }),
  );
  await page.getByRole("button", { name: "بستن راهنما" }).click();
  await page.reload();
  await assertVisible(page.locator(".bottom-nav"));
  assert.equal(
    await page.getByRole("heading", { name: "شروع کار با پرتایم" }).count(),
    0,
  );
  await go("/customer/profile");
  await assertVisible(page.getByRole("button", { name: "خروج از حساب" }));
  assert.match(
    await page
      .locator(".profile-menu")
      .locator(":scope > *")
      .last()
      .innerText(),
    /خروج از حساب/,
  );
  await page.screenshot({
    path: output + "/customer-profile.png",
    fullPage: true,
  });
  await go("/customer/businesses");
  await assertVisible(page.locator(".explore-entry").first());
  assert.ok(
    await page
      .locator(".explore-entry")
      .first()
      .innerText()
      .then((x) => x.includes("عضو")),
  );
  await page.screenshot({
    path: output + "/customer-explore.png",
    fullPage: true,
  });
  const businesses = await api("customer", "/customer/businesses");
  assert.ok(businesses.length > 0);
  const business =
    businesses.find((b) => b.name.includes("تعمیرگاه خودرو پویش")) ||
    businesses[0];
  await go("/customer/details?business=" + business.id);
  await assertVisible(
    page.getByRole("heading", { name: "موعدهای مراجعه دوره‌ای" }),
  );
  const recurring = await api(
    "customer",
    `/customer/businesses/${business.id}/recurring`,
  );
  if (recurring.length) {
    await page
      .getByRole("button", { name: "تغییر موعد مراجعه" })
      .first()
      .click();
    await page.getByRole("button", { name: "ذخیره موعد", exact: true }).click();
    await assertVisible(
      page.getByRole("status").filter({ hasText: "موعد مراجعه ذخیره شد" }),
    );
    const overridden = await api(
      "customer",
      `/customer/businesses/${business.id}/recurring`,
    );
    assert.ok(overridden.some((r) => r.customerOverride));
  }
  const preferred = await api(
    "customer",
    `/customer/businesses/${business.id}/preferences`,
  );
  await page.getByRole("button", { name: "شنبه", exact: true }).click();
  const savedPrefs = page.waitForResponse(r => r.url().endsWith(`/customer/businesses/${business.id}/preferences`) && r.request().method() === "POST");
  await page.getByRole("button", { name: "ذخیره تنظیمات" }).click();
  assert.equal((await savedPrefs).status(), 204);
  const changed = await api(
    "customer",
    `/customer/businesses/${business.id}/preferences`,
  );
  assert.equal(changed.weekdays, preferred.weekdays ^ 64);
  await go("/customer/appointments?businessId=" + business.id);
  await assertVisible(page.getByLabel("خدمت", { exact: true }));
  const opts = await api(
    "customer",
    `/customer/businesses/${business.id}/booking-options`,
  );
  assert.ok(opts.services.length);
  await page
    .getByLabel("خدمت", { exact: true })
    .selectOption(String(opts.services[0].id));
  const before = await api(
    "customer",
    `/customer/businesses/${business.id}/bookings`,
  );
  const beforeIds = new Set(before.map((b) => b.id));
  let picked;
  for (let i = 1; i < 10; i++) {
    const d = new Date();
    d.setUTCDate(d.getUTCDate() + i);
    const iso = d.toISOString().slice(0, 10);
    const slots = await api(
      "customer",
      `/customer/businesses/${business.id}/booking-availability?date=${iso}&slots=true`,
    );
    if (slots.length) {
      picked = { iso, slot: slots[0] };
      break;
    }
  }
  assert.ok(picked, "Expected bookable date");
  const [gy, gm, gd] = picked.iso.split("-").map(Number);
  const j = toJalaali(gy, gm, gd);
  await page.getByLabel("سال", { exact: true }).selectOption(String(j.jy));
  await page.getByLabel("ماه", { exact: true }).selectOption(String(j.jm));
  await page.getByLabel("روز", { exact: true }).selectOption(String(j.jd));
  await assertVisible(
    page.locator(".slot-grid button:not([disabled])").first(),
  );
  await page.locator(".slot-grid button:not([disabled])").first().click();
  await page.screenshot({
    path: output + "/customer-booking.png",
    fullPage: true,
  });
  await page.getByRole("button", { name: "تأیید و ارسال درخواست" }).click();
  await assertVisible(
    page.getByRole("status").filter({ hasText: "درخواست نوبت ثبت شد" }),
  );
  const customerBookings = await api(
    "customer",
    `/customer/businesses/${business.id}/bookings`,
  );
  const booked = customerBookings.find(
    (b) =>
      !beforeIds.has(b.id) &&
      b.date === picked.iso &&
      b.status === "pending" &&
      b.businessServiceId === String(opts.services[0].id),
  );
  assert.ok(booked, "Created booking persisted");
  await phoneLogin(
    "provider",
    process.env.PERTIME_TEST_PROVIDER || "09000005001",
  );
  await go("/provider/profile");
  await assertVisible(page.getByRole("button", { name: "خروج از حساب" }));
  assert.match(
    await page
      .locator(".profile-menu")
      .locator(":scope > *")
      .last()
      .innerText(),
    /خروج از حساب/,
  );
  await page.screenshot({
    path: output + "/provider-profile.png",
    fullPage: true,
  });
  await go("/provider/setup");
  await assertVisible(page.getByLabel("انتخاب کسب‌وکار"));
  await page.getByLabel("انتخاب کسب‌وکار").selectOption(String(business.id));
  await page.getByRole("button", { name: "مدیریت تصویر کسب‌وکار" }).click();
  const photoChooser = page.waitForEvent("filechooser");
  await page
    .getByRole("dialog")
    .getByRole("button", { name: /انتخاب تصویر|ویرایش تصویر/ })
    .click();
  await (await photoChooser).setFiles("public/icons/pertime-192.png");
  await assertVisible(
    page.getByRole("status").filter({ hasText: "عکس کسب‌وکار ذخیره شد" }),
  );
  const withPhoto = await api("provider", "/provider/businesses");
  assert.equal(withPhoto.find((b) => b.id === business.id).hasPhoto, true);
  await go("/provider/appointments?businessId=" + business.id);
  await assertVisible(
    page.getByRole("heading", { name: "مدیریت درخواست‌های نوبت" }),
  );
  const target = page.locator(`[data-booking-id="${booked.id}"]`);
  await assertVisible(target);
  const acceptedBooking = page.waitForResponse(r => r.url().endsWith(`/bookings/${booked.id}/status`) && r.request().method() === "POST");
  await target.getByRole("button", { name: "تأیید", exact: true }).click();
  assert.equal((await acceptedBooking).status(), 200);
  const after = await api(
    "provider",
    `/provider/businesses/${business.id}/bookings`,
  );
  assert.equal(after.find((x) => x.id === booked.id)?.status, "accepted");
  await go("/provider/relationships?businessId=" + business.id);
  await assertVisible(
    page.getByRole("button", { name: "ایجاد کد دعوت یک‌بارمصرف" }),
  );
  await page.getByRole("button", { name: "ایجاد کد دعوت یک‌بارمصرف" }).click();
  await assertVisible(page.getByAltText("کد QR یک‌بارمصرف"));
  await page.screenshot({
    path: output + "/provider-invitation.png",
    fullPage: true,
  });
  await go("/provider/services?businessId=" + business.id);
  await assertVisible(page.getByRole("heading", { name: "مدیریت خدمات" }));
  await assertVisible(page.getByRole("button", { name: "افزودن خدمت" }));
  await page.screenshot({
    path: output + "/provider-services.png",
    fullPage: true,
  });
  await go("/provider/schedule");
  await assertVisible(page.getByRole("button", { name: "ذخیره اطلاعات" }));
  await page.screenshot({
    path: output + "/provider-schedule.png",
    fullPage: true,
  });
  await go("/customer/check-in");
  await assertVisible(page.getByLabel("کسب‌وکار"));
  await page.getByLabel("کسب‌وکار").selectOption(String(business.id));
  await page.getByRole("button", { name: "ایجاد کد پذیرش" }).click();
  await assertVisible(page.getByAltText("کد QR یک‌بارمصرف"));
  await page.screenshot({
    path: output + "/customer-check-in.png",
    fullPage: true,
  });
  await page.getByText("نمایش متن کد", { exact: true }).click();
  const checkInCode = await page.locator(".qr-view code").innerText();
  await go("/provider/check-in");
  await assertVisible(page.getByLabel("کسب‌وکار"));
  await page.getByLabel("کسب‌وکار").selectOption(String(business.id));
  await page.getByLabel("کد پذیرش", { exact: true }).fill(checkInCode);
  await page.getByRole("button", { name: "تأیید پذیرش" }).click();
  await assertVisible(page.getByText(/پذیرش .* ثبت شد/));
  await go("/provider/wallets");
  await assertVisible(page.getByLabel("کسب‌وکار"));
  await page.getByLabel("کسب‌وکار").selectOption(String(business.id));
  await assertVisible(page.getByText("اعتبار کیف پول", { exact: true }));
  if (
    await page.getByRole("button", { name: "ادامه به درگاه پرداخت" }).count()
  ) {
    await page.getByLabel("مبلغ شارژ (ریال)").fill("100000");
    await page.getByRole("button", { name: "ادامه به درگاه پرداخت" }).click();
    await assertVisible(
      page.getByRole("heading", { name: "درگاه پرداخت آزمایشی" }),
    );
    await page.getByRole("button", { name: "پرداخت ناموفق" }).click();
    await assertVisible(page.getByText("پرداخت ناموفق", { exact: true }));
  }

  if (
    process.env.PERTIME_TEST_ADMIN &&
    process.env.PERTIME_TEST_ADMIN_PASSWORD
  ) {
    await go("/login/admin");
    await page.getByLabel("نام کاربری").fill(process.env.PERTIME_TEST_ADMIN);
    await page
      .getByLabel("گذرواژه")
      .fill(process.env.PERTIME_TEST_ADMIN_PASSWORD);
    await page.getByRole("button", { name: "ورود به پنل" }).click();
    await page.waitForURL("**/#/admin");
    await assertVisible(page.locator(".dashboard-metric").first());
    await page.setViewportSize({ width: 1366, height: 900 });
    await page.screenshot({
      path: output + "/admin-dashboard.png",
      fullPage: true,
    });
    await go("/admin/categories");
    await assertVisible(page.getByRole("columnheader", { name: "عنوان" }));
    await go("/admin/businesses");
    await assertVisible(page.getByRole("columnheader", { name: "وضعیت" }));
    await page.screenshot({
      path: output + "/admin-businesses.png",
      fullPage: true,
    });
  }
  // Login to another role may not invalidate the original HttpOnly role session.
  await go("/customer/notifications");
  await assertVisible(page.getByRole("heading", { name: "اعلان‌ها" }));
  await go("/customer/profile");
  await assertVisible(page.getByRole("button", { name: "خروج از حساب" }));
  await page.getByRole("button", { name: "خروج از حساب" }).click();
  await page.waitForURL("**/#/login/customer");
  await go("/provider/profile");
  await assertVisible(page.getByRole("button", { name: "خروج از حساب" }));
  assert.equal(errors.length, 0, errors.join("\n"));
  console.log(
    "PASS real Laravel + React role login, member-first explore, configured booking, provider approval, QR issue, check-in issue, role-isolated logout, admin dashboard/catalog; screenshots: " +
      output,
  );
} catch (e) {
  await page
    .screenshot({ path: output + "/failure.png", fullPage: true })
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
