import http from "node:http";
import { once } from "node:events";
import { test } from "node:test";
import assert from "node:assert/strict";
import { randomBytes } from "node:crypto";
import { setTimeout as sleep } from "node:timers/promises";
import { WebSocket } from "ws";
import { createGateway } from "./gateway.mjs";

const origin = "http://localhost:4200";
const host = "localhost:4200";
const token = () => randomBytes(32).toString("hex");
async function listen(server) {
  server.listen(0, "127.0.0.1");
  await once(server, "listening");
  return `http://127.0.0.1:${server.address().port}`;
}
function attach(base, role, cookie, options = {}) {
  const ws = new WebSocket(base.replace("http:", "ws:") + "/realtime/" + role, {
    origin: options.origin ?? origin,
    headers: { Host: options.host ?? host, ...(cookie ? { Cookie: cookie } : {}) },
    handshakeTimeout: 12000,
  });
  const messages = [];
  ws.on("message", data => messages.push(data.toString()));
  ws.on("error", () => {});
  return { ws, messages };
}
async function rejected(base, role, cookie, options = {}) {
  const { ws } = attach(base, role, cookie, options);
  return new Promise((resolve, reject) => {
    ws.once("unexpected-response", (_request, response) => {
      response.resume(); ws.terminate(); resolve(response.statusCode);
    });
    ws.once("open", () => { ws.terminate(); reject(new Error("Unexpected upgrade")); });
    ws.once("error", reject);
    ws.once("close", () => reject(new Error("Socket closed before rejection status")));
  });
}
async function until(check, timeout = 4000) {
  const end = Date.now() + timeout;
  while (!check() && Date.now() < end) await sleep(20);
  assert.ok(check(), "Expected condition not observed");
}
test("exact origin, fixed role, committed marker fanout, foreign actor isolation and live revocation", { timeout: 90000 }, async () => {
  const customer = token(), provider = token(), stranger = token();
  const states = new Map([
    [customer, { role: "customer", revision: "0" }],
    [provider, { role: "provider", revision: "0" }],
    [stranger, { role: "customer", revision: "0" }],
  ]);
  let probes = 0;
  const api = http.createServer((req, res) => {
    probes++;
    const role = req.headers["x-pertime-panel"];
    const value = req.headers.cookie?.split("=")[1];
    const state = states.get(value);
    if (!state || state.role !== role || req.url !== `/api/v1/realtime/${role}/revision` ||
        req.headers.cookie !== `pertime_${role}=${value}`) {
      res.writeHead(401); res.end(); return;
    }
    res.setHeader("Content-Type", "application/json");
    res.end(JSON.stringify({ revision: state.revision }));
  });
  const apiBase = await listen(api);
  const gateway = createGateway({ development: true, origins: { [origin]: ["customer", "provider"] }, api: apiBase, interval: 100 });
  const base = await listen(gateway.server);
  try {
    assert.equal(await rejected(base, "customer", `pertime_customer=${customer}`, { origin: "http://foreign.invalid" }), 403);
    assert.equal(await rejected(base, "customer", `pertime_customer=${customer}`, { host:"foreign.invalid" }), 403);
    assert.equal(probes, 0);
    assert.equal(await rejected(base, "admin", `pertime_admin=${customer}`), 403);
    assert.equal(await rejected(base, "customer?accountId=123", `pertime_customer=${customer}`), 403);
    assert.equal(await rejected(base, "customer"), 401);
    assert.equal(await rejected(base, "provider", `pertime_customer=${customer}`), 401);
    assert.equal(await rejected(base, "provider", `pertime_provider=${customer}`), 401);
    assert.equal(await rejected(base, "customer", `pertime_customer=${customer};pertime_customer=${stranger}`), 401);
    const c = attach(base, "customer", `pertime_customer=${customer}`);
    const p = attach(base, "provider", `pertime_provider=${provider}`);
    const x = attach(base, "customer", `pertime_customer=${stranger}`);
    await until(() => [c,p,x].every(a => a.messages[0] === "sync"));
    states.get(customer).revision = "1";
    states.get(provider).revision = "1";
    await until(() => c.messages.includes("booking.changed") && p.messages.includes("booking.changed"));
    await sleep(250);
    assert.deepEqual(c.messages, ["sync","booking.changed"]);
    assert.deepEqual(p.messages, ["sync","booking.changed"]);
    assert.deepEqual(x.messages, ["sync"]);
    // No repeated change on unchanged committed revision; client cannot send
    // a recipient or operation command.
    const rejectedSend = once(x.ws, "close"); x.ws.send('{"join":"other"}');
    assert.equal((await rejectedSend)[0], 1008);
    const revoked = once(c.ws, "close"); states.delete(customer);
    assert.equal((await revoked)[0], 1008);
    assert.equal(await rejected(base, "customer", `pertime_customer=${customer}`), 401);
    p.ws.close();
  } finally {
    await gateway.close();
    api.closeAllConnections();
    await new Promise(resolve => api.close(resolve));
  }
});
test("unsafe development/production endpoint configurations fail closed", () => {
  assert.throws(() => createGateway({ development: true, origins: { "http://example.invalid": ["customer"] }, api:"http://localhost:8080" }));
  assert.throws(() => createGateway({ origins: { "https://panel.invalid": ["customer"] }, api:"https://api.invalid" }));
  assert.throws(() => createGateway({ development: true, origins: { "http://localhost:4200": ["customer"] }, api:"http://remote.invalid" }));
});
