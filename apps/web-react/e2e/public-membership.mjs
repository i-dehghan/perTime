import { chromium } from "playwright";
import assert from "node:assert/strict";
import { mkdir } from "node:fs/promises";
const base = process.env.PERTIME_TEST_URL || "http://127.0.0.1:4200";
assert.match(
  base,
  /^http:\/\/127\.0\.0\.1:\d+$/,
  "Requires a disposable synthetic loopback fixture",
);
const output =
  process.env.PERTIME_TEST_ARTIFACTS || "/tmp/pertime-membership-browser";
await mkdir(output, { recursive: true });
const realtime = process.env.PERTIME_MEMBERSHIP_REALTIME === "true";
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
let external = 0;
await context.route("**/*", (route) => {
  if (
    route
      .request()
      .url()
      .startsWith(base + "/")
  )
    return route.continue();
  external++;
  return route.abort();
});
const customer = await context.newPage(),
  provider = await context.newPage();
const errors = [];
const sockets = { customer: false, provider: false };
for (const [role, page] of [
  ["customer", customer],
  ["provider", provider],
]) {
  page.setDefaultTimeout(45000);
  page.on("pageerror", (e) => errors.push(e.message));
  page.on("dialog", (d) => d.accept());
  page.on("websocket", (socket) => {
    if (socket.url().endsWith(`/realtime/${role}`))
      socket.on("framereceived", () => {
        sockets[role] = true;
      });
  });
}
const go = (page, path) => page.goto(base + "/#" + path);
const visible = (locator) =>
  locator.waitFor({ state: "visible", timeout: 45000 });
async function login(page, role, mobile) {
  await go(page, `/login/${role}`);
  await page.getByLabel("شماره موبایل").fill(mobile);
  const response = page.waitForResponse(
    (r) =>
      r.url().endsWith("/api/v1/identity/otp/request") &&
      r.request().method() === "POST",
  );
  await page.getByRole("button", { name: "دریافت کد ورود" }).click();
  const challenge = await (await response).json();
  const code = page.getByLabel("کد چهار رقمی");
  await visible(code);
  assert.match(challenge.testCode, /^\d{4}$/);
  assert.equal(await code.inputValue(), challenge.testCode);
  await page.getByRole("button", { name: "تأیید و ورود" }).click();
  await page.waitForURL(`**/#/${role}`);
  const guide = page.getByRole("button", { name: "بستن راهنما" });
  if (await guide.count()) await guide.click();
}
async function api(role, path, expected = 200) {
  const response = await context.request.get(
    `${base}/api/v1/operations${path}`,
    { headers: { "X-PerTime-Panel": role } },
  );
  assert.equal(response.status(), expected, path);
  return expected === 200 ? response.json() : null;
}
async function write(page, path, button) {
  const response = page.waitForResponse(
    (r) => r.url().endsWith(path) && r.request().method() === "POST",
  );
  await button.click();
  const saved = await response;
  assert.equal(saved.status(), 200, path);
  return saved.json();
}
try {
  await login(provider, "provider", "09000005001");
  const [business] = await api("provider", "/provider/businesses");
  assert.ok(business);
  const ownerPath = `/provider/businesses/${business.id}/relationships`;
  await go(provider, `/provider/relationships?businessId=${business.id}`);
  await visible(provider.getByRole("button", { name: "ارسال درخواست ارتباط" }));
  await login(customer, "customer", "09000004012");
  const initial = await api("customer", `/customer/explore/${business.id}`);
  assert.equal(initial.membershipState, null);
  assert.equal(initial.isMember, false);
  assert.equal(initial.hasPhoto, false);
  assert.ok(
    !("address" in initial) &&
      !("latitude" in initial) &&
      !("services" in initial),
  );
  await go(customer, "/customer/businesses");
  const search = customer.getByLabel("جستجوی کسب‌وکار");
  await search.fill(business.name);
  const card = customer.locator(
    `.explore-entry[data-business-id="${business.id}"]`,
  );
  await visible(card);
  assert.equal(await card.getAttribute("data-member"), "false");
  await card
    .getByRole("link", { name: `مشاهده پروفایل ${business.name}` })
    .click();
  await customer.waitForURL(`**/#/customer/businesses/${business.id}`);
  await visible(customer.getByRole("heading", { name: business.name }));
  const submit = customer.getByRole("button", { name: "ارسال درخواست عضویت" });
  assert.ok(await submit.isDisabled());
  assert.equal(
    await customer.getByRole("link", { name: "گرفتن نوبت" }).count(),
    0,
  );
  assert.equal(await customer.locator('img[src*="/photo"]').count(), 0);
  await customer.screenshot({
    path: output + "/membership-public-profile-400.png",
    fullPage: true,
  });
  await customer.setViewportSize({ width: 320, height: 780 });
  assert.ok(
    await customer.evaluate(
      () => document.documentElement.scrollWidth <= window.innerWidth,
    ),
  );
  await customer.screenshot({
    path: output + "/membership-public-profile-320.png",
    fullPage: true,
  });
  await customer.getByRole("checkbox").check();
  const request = await write(
    customer,
    "/customer/relationships/request",
    submit,
  );
  assert.ok(request.id);
  assert.equal(request.state, "pending");
  assert.equal(request.direction, "customer");
  await visible(customer.locator(".public-membership-state.pending"));
  assert.equal(
    await customer.getByRole("button", { name: "ارسال درخواست عضویت" }).count(),
    0,
  );
  await api(
    "customer",
    `/customer/businesses/${business.id}/booking-options`,
    404,
  );
  await api(
    "customer",
    `/customer/businesses/${business.id}/visit-history`,
    404,
  );
  await customer.screenshot({
    path: output + "/membership-pending.png",
    fullPage: true,
  });
  if (!realtime) await provider.reload();
  const row = provider.locator(`[data-relationship-id="${request.id}"]`);
  await visible(row);
  assert.ok((await row.innerText()).includes("درخواست مشتری"));
  assert.ok((await row.innerText()).includes("••••4012"));
  await provider.screenshot({
    path: output + "/membership-provider-pending.png",
    fullPage: true,
  });
  const decision = await write(
    provider,
    ownerPath + `/${request.id}/decision`,
    row.getByRole("button", { name: "تأیید عضویت مشتری" }),
  );
  assert.equal(decision.state, "granted");
  if (!realtime) await customer.reload();
  await visible(customer.getByRole("link", { name: "گرفتن نوبت" }));
  await visible(customer.getByRole("link", { name: "خدمات و سابقه مراجعه" }));
  assert.equal(
    (await api("customer", `/customer/explore/${business.id}`)).isMember,
    true,
  );
  await api("customer", `/customer/businesses/${business.id}/booking-options`);
  await customer.screenshot({
    path: output + "/membership-member-profile.png",
    fullPage: true,
  });
  await customer.getByRole("link", { name: "بازگشت" }).click();
  await visible(
    customer.locator(
      `.explore-entry[data-business-id="${business.id}"][data-member=true]`,
    ),
  );
  await go(customer, "/customer/relationships");
  const customerRow = customer.locator(
    `[data-relationship-id="${request.id}"]`,
  );
  await visible(customerRow);
  assert.equal(
    await customerRow.getByRole("button", { name: "تأیید عضویت" }).count(),
    0,
  );
  await write(
    customer,
    `/customer/relationships/${request.id}/decision`,
    customerRow.getByRole("button", { name: "لغو رضایت" }),
  );
  await go(customer, `/customer/businesses/${business.id}`);
  await visible(customer.locator(".public-membership-state.closed"));
  await api(
    "customer",
    `/customer/businesses/${business.id}/booking-options`,
    404,
  );
  if (realtime) assert.deepEqual(sockets, { customer: true, provider: true });
  assert.deepEqual(errors, []);
  assert.equal(external, 0);
  console.log(
    `PASS real business card/profile membership request, cloud-independent directional approval, protected pending/revoked access, member ordering and 320/400px; realtime=${realtime}`,
  );
} catch (e) {
  await customer
    .screenshot({
      path: output + "/membership-failure-customer.png",
      fullPage: true,
    })
    .catch(() => {});
  await provider
    .screenshot({
      path: output + "/membership-failure-provider.png",
      fullPage: true,
    })
    .catch(() => {});
  console.error(
    await customer
      .locator("body")
      .innerText()
      .catch(() => ""),
  );
  throw e;
} finally {
  await browser.close();
}
