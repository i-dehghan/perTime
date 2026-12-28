import { chromium } from "playwright";
import assert from "node:assert/strict";
import { setTimeout as sleep } from "node:timers/promises";

const origins = {
  customer: process.env.PERTIME_CUSTOMER_TEST_URL || "http://127.0.0.1:4174",
  provider: process.env.PERTIME_PROVIDER_TEST_URL || "http://localhost:4175",
  admin: process.env.PERTIME_ADMIN_TEST_URL || "http://127.0.0.1:4176",
};
for (const value of Object.values(origins)) {
  const url = new URL(value);
  assert.ok(["localhost", "127.0.0.1", "[::1]"].includes(url.hostname) &&
    process.env.PERTIME_REALTIME_SYNTHETIC_TEST === "true", "Isolated loopback fixture required");
}
const browser = await chromium.launch({
  executablePath: process.env.CHROMIUM_EXECUTABLE || undefined,
  headless: true,
  args: ["--no-sandbox", "--disable-dev-shm-usage"],
});
let contexts = [];
async function request(context, role, path, body, expected = 200) {
  const response = await context.request.fetch(origins[role] + "/api/v1/" + path, {
    method: body === undefined ? "GET" : "POST",
    headers: { "X-PerTime-Panel": role, Accept: "application/json",
      ...(body === undefined ? {} : { "X-PerTime-Identity": "1", Origin: origins[role] }) },
    ...(body === undefined ? {} : { data: body }),
  });
  assert.equal(response.status(), expected, `HTTP status for ${role}/${path}`);
  return expected === 200 ? response.json() : null;
}
async function signIn(context, role, mobile) {
  const access = await request(context, role, "identity/access-mode");
  assert.equal(access.testAuthentication, true);
  const c = await request(context, role, "identity/otp/request", { mobile, role });
  const result = await request(context, role, "identity/otp/verify", { mobile, role, challengeId: c.challengeId, code: c.testCode });
  assert.equal(result.role, role);
}
async function wait(condition, message, timeout = 25000) {
  const deadline = Date.now() + timeout;
  while (!condition() && Date.now() < deadline) await sleep(50);
  assert.ok(condition(), message);
}
try {
  const panels = {};
  for (const role of Object.keys(origins)) {
    const context = await browser.newContext({ viewport: { width: role === "admin" ? 1280 : 400, height: 860 } });
    contexts.push(context);
    const page = await context.newPage();
    const frames = [];
    const apiReads = [];
    page.on("websocket", ws => {
      if (ws.url().endsWith("/realtime/" + role)) {
        ws.on("framereceived", data => frames.push(String(data.payload)));
      }
    });
    page.on("response", response => {
      if (response.request().method() === "GET" && new URL(response.url()).pathname.endsWith("/bookings") && response.ok()) apiReads.push(response.url());
    });
    await page.goto(origins[role] + "/#/login/" + (role === "customer" ? "provider" : "customer"));
    await page.waitForURL(/#\/login\/(customer|provider|admin)$/);
    await page.getByText("ورود", { exact: false }).first().waitFor();
    await page.waitForURL(new RegExp("#/login/" + role + "$"));
    assert.equal(await page.locator("html").getAttribute("data-panel"), role);
    const manifest = await context.request.get(origins[role] + "/manifest.webmanifest");
    assert.equal((await manifest.json()).id, "/" + role + "-panel");
    const denied = await context.request.get(origins[role] + "/api/v1/operations/" + (role === "customer" ? "provider" : "customer") + "/businesses");
    assert.equal(denied.status(), 404);
    assert.equal((await context.request.get(origins[role] + "/api/v1/realtime/provider/revision")).status(), 404);
    panels[role] = { context, page, frames, apiReads };
  }
  await signIn(panels.customer.context, "customer", "09000004001");
  await signIn(panels.provider.context, "provider", "09000005001");
  if (process.env.PERTIME_TEST_ADMIN && process.env.PERTIME_TEST_ADMIN_PASSWORD) {
    const admin = await request(panels.admin.context, "admin", "identity/admin/login", {
      username: process.env.PERTIME_TEST_ADMIN, password: process.env.PERTIME_TEST_ADMIN_PASSWORD,
    });
    assert.equal(admin.role, "admin");
    await panels.admin.page.goto(origins.admin + "/#/customer");
    await panels.admin.page.waitForURL(/#\/admin$/);
  }
  const providerBusiness = (await request(panels.provider.context, "provider", "operations/provider/businesses"))[0];
  const bid = providerBusiness.id;
  const cp = `operations/customer/businesses/${bid}`;
  const pp = `operations/provider/businesses/${bid}`;
  for (const role of ["customer", "provider"]) {
    const panel = panels[role];
    await panel.page.goto(origins[role] + `/#/${role}/appointments?businessId=${bid}`);
    await wait(() => panel.apiReads.length > 0 && panel.frames.includes("sync"), role + " connected and authorized listing");
  }
  const options = await request(panels.customer.context, "customer", cp + "/booking-options");
  const serviceId = options.services[0].id;
  let slot, date;
  for (let days = 100; days < 107; days++) {
    date = new Date(Date.now() + days * 86400000).toISOString().slice(0,10);
    const result = await request(panels.customer.context,"customer",`${cp}/booking-availability?date=${date}&serviceId=${serviceId}`);
    slot = (Array.isArray(result) ? result : result.slots)
      .find(s => s.available !== false && s.isAvailable !== false && s.disabled !== true);
    if (slot) break;
  }
  assert.ok(slot);
  const counts = () => Object.fromEntries(["customer","provider"].map(r => [r, {
    reads: panels[r].apiReads.length, frames: panels[r].frames.filter(m => m === "booking.changed").length,
  }]));
  async function bothAfter(before) {
    for (const role of ["customer","provider"]) {
      await wait(() => counts()[role].frames > before[role].frames && counts()[role].reads > before[role].reads,
        role + " actual browser received change and refetched without refresh");
    }
  }
  let before = counts();
  const booking = await request(panels.customer.context, "customer", cp + "/bookings", { date, serviceId, start: slot.start, end: slot.end });
  await bothAfter(before);
  before = counts();
  await request(panels.provider.context, "provider", pp + `/bookings/${booking.id}/status`, { status: "accepted" });
  await bothAfter(before);
  before = counts();
  await request(panels.customer.context, "customer", cp + `/bookings/${booking.id}/cancel`, {});
  await bothAfter(before);
  const logout = await request(panels.customer.context, "customer", "identity/logout", {}, 204);
  assert.equal(logout, null);
  await panels.customer.page.waitForURL(/#\/login\/customer$/, { timeout: 25000 });
  assert.equal((await request(panels.provider.context, "provider", "identity/me")).role, "provider");
  console.log("Three built role panels: fixed routes/manifest/API isolation; customer and provider native socket create/accept/cancel invalidation and scoped logout passed.");
} finally {
  for (const context of contexts) await context.close();
  await browser.close();
}
