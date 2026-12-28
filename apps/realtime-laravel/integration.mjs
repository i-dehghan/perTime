/** Real synthetic Laravel SQLite/PG endpoints + native WebSockets, no external traffic. */
import assert from "node:assert/strict";
import { once } from "node:events";
import { setTimeout as sleep } from "node:timers/promises";
import { createGateway } from "./gateway.mjs";
import { WebSocket } from "ws";

const api = process.env.PERTIME_TEST_API ?? "http://127.0.0.1:8080";
const backend = new URL(api);
assert.equal(backend.origin, api);
assert.ok(["127.0.0.1", "localhost"].includes(backend.hostname) &&
  process.env.PERTIME_REALTIME_SYNTHETIC_TEST === "true", "Run against an explicitly isolated synthetic fixture only.");
const origin = "http://localhost:4200";
async function request(path, role, cookie, body, expected = 200) {
  const response = await fetch(api + "/api/v1/" + path, {
    method: body === undefined ? "GET" : "POST", redirect: "error", cache: "no-store",
    headers: { Accept: "application/json", "X-PerTime-Panel": role,
      ...(cookie ? { Cookie: cookie } : {}),
      ...(body === undefined ? {} : { "X-PerTime-Identity": "1", "Content-Type": "application/json" }) },
    ...(body === undefined ? {} : { body: JSON.stringify(body) }),
  });
  assert.equal(response.status, expected, `Unexpected HTTP status for ${path}`);
  const data = response.status === 204 ? undefined : await response.json();
  return { data, cookie: response.headers.getSetCookie().find(c => c.startsWith(`pertime_${role}=`))?.split(";")[0] };
}
async function signIn(role, mobile) {
  const initial = await request("identity/access-mode", role);
  assert.equal(initial.data.testAuthentication, true);
  const c = (await request("identity/otp/request", role, undefined, { mobile, role })).data;
  assert.ok(/^\d{4}$/.test(c.testCode), "Fixture code required");
  const result = await request("identity/otp/verify", role, undefined, { mobile, role, challengeId: c.challengeId, code: c.testCode });
  assert.equal(result.data.role, role);
  assert.ok(result.cookie?.startsWith(`pertime_${role}=`));
  return result.cookie;
}
const gateway = createGateway({ development: true, origins: { [origin]: ["customer", "provider"] }, api, interval: 2500 });
gateway.server.listen(0, "127.0.0.1");
await once(gateway.server, "listening");
const base = `ws://127.0.0.1:${gateway.server.address().port}`;
function connect(role, cookie, customOrigin = origin) {
  const ws = new WebSocket(base + "/realtime/" + role, {
    origin: customOrigin, headers: { Host: "localhost:4200", ...(cookie ? { Cookie: cookie } : {}) },
    handshakeTimeout: 12000,
  });
  const messages = [];
  ws.on("message", data => messages.push(data.toString()));
  ws.on("error", () => {});
  return { ws, messages };
}
async function reject(role, cookie, customOrigin, status) {
  const { ws } = connect(role, cookie, customOrigin);
  return new Promise((resolve, fail) => {
    ws.once("unexpected-response", (_request, res) => {
      res.resume(); ws.terminate();
      if (res.statusCode === status) resolve(); else fail(new Error("Unexpected rejection status"));
    });
    ws.once("open", () => { ws.terminate(); fail(new Error("Unexpected upgrade")); });
  });
}
async function until(check, timeout = 45000) {
  const end = Date.now() + timeout;
  while (!check() && Date.now() < end) await sleep(30);
  assert.ok(check(), "Expected WebSocket event absent");
}
try {
  const ct = await signIn("customer", "09000004001");
  const pt = await signIn("provider", "09000005001");
  const ot = await signIn("customer", "09000004012");
  await reject("customer", undefined, origin, 401);
  await reject("provider", ct, origin, 401);
  await reject("customer", ct, "http://foreign.invalid", 403);
  const c = connect("customer", ct), p = connect("provider", pt), x = connect("customer", ot);
  await until(() => [c,p,x].every(a => a.messages[0] === "sync"));
  const businesses = (await request("operations/provider/businesses", "provider", pt)).data;
  assert.ok(businesses.length);
  const bid = businesses[0].id;
  const customerPath = `operations/customer/businesses/${bid}`;
  const providerPath = `operations/provider/businesses/${bid}`;
  const options = (await request(customerPath + "/booking-options", "customer", ct)).data;
  const serviceId = options.services[0].id;
  let slot, date;
  for (let days = 90; days < 97; days++) {
    date = new Date(Date.now() + days * 86400000).toISOString().slice(0,10);
    const availability = (await request(`${customerPath}/booking-availability?date=${date}&serviceId=${serviceId}`, "customer", ct)).data;
    const values = Array.isArray(availability) ? availability : availability.slots;
    slot = values.find(s => s.available !== false && s.isAvailable !== false && s.disabled !== true);
    if (slot) break;
  }
  assert.ok(slot, "Fixture has an available future slot");
  const body = { date, serviceId, start: slot.start, end: slot.end };
  const id = (await request(customerPath + "/bookings", "customer", ct, body)).data.id;
  await until(() => c.messages.length === 2 && p.messages.length === 2);
  assert.deepEqual(c.messages, ["sync","booking.changed"]);
  assert.deepEqual(p.messages, ["sync","booking.changed"]);
  await request(`${providerPath}/bookings/${id}/status`, "provider", pt, { status: "accepted" });
  await until(() => c.messages.length === 3 && p.messages.length === 3);
  assert.equal((await request(customerPath + "/bookings", "customer", ct)).data.find(b => b.id === id).status, "accepted");
  await request(`${providerPath}/bookings/${id}/status`, "provider", pt, { status: "accepted" });
  await sleep(5500);
  assert.equal(c.messages.length, 3); assert.equal(p.messages.length, 3);
  await request(`${customerPath}/bookings/${id}/cancel`, "customer", ct, {});
  await until(() => c.messages.length === 4 && p.messages.length === 4);
  assert.equal((await request(providerPath + "/bookings", "provider", pt)).data.find(b => b.id === id).status, "cancelled");
  assert.deepEqual(x.messages, ["sync"]);
  const logout = once(c.ws, "close");
  await request("identity/logout", "customer", ct, {}, 204);
  assert.equal((await logout)[0], 1008);
  await reject("customer", ct, origin, 401);
  p.ws.close(); x.ws.close();
  console.log("Actual Laravel realtime: both actors create/accept/cancel, idempotency, origin/role/outsider denial and revoked session passed.");
} finally {
  await gateway.close();
}
