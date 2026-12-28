import http from "node:http";
import https from "node:https";
import { readFileSync } from "node:fs";
import { createHash } from "node:crypto";
import { pathToFileURL } from "node:url";
import { WebSocketServer, WebSocket } from "ws";

const roles = new Set(["customer", "provider"]);
const loopback = new Set(["localhost", "127.0.0.1", "[::1]"]);
const TOKEN = /^[a-f0-9]{64}$/;
function parseOrigin(value, development) {
  const url = new URL(value);
  if (value !== url.origin || !["https:", "http:"].includes(url.protocol) ||
      (url.protocol === "http:" && !(development && loopback.has(url.hostname)))) {
    throw new Error("Realtime origin must be exact HTTPS (HTTP is loopback-only development).");
  }
  return url;
}
export function configFromEnv(env) {
  const development = env.PERTIME_REALTIME_DEVELOPMENT === "true";
  const origins = JSON.parse(env.PERTIME_REALTIME_ORIGINS ||
    (development ? '{"http://127.0.0.1:4200":["customer","provider"],"http://localhost:4200":["customer","provider"],"http://localhost:4201":["customer"],"http://localhost:4202":["provider"],"http://127.0.0.1:4201":["customer"],"http://127.0.0.1:4202":["provider"]}' : "{}"));
  const api = env.PERTIME_REALTIME_API_TARGET || (development ? "http://127.0.0.1:8080" : "");
  const host = env.PERTIME_REALTIME_HOST || "127.0.0.1";
  if (development && !["127.0.0.1", "::1"].includes(host)) throw new Error("Development realtime must bind loopback.");
  const tlsCert = env.PERTIME_REALTIME_TLS_CERT;
  const tlsKey = env.PERTIME_REALTIME_TLS_KEY;
  if (!development && (!tlsCert || !tlsKey)) throw new Error("Realtime TLS certificate and key are required.");
  if (Boolean(tlsCert) !== Boolean(tlsKey)) throw new Error("Supply both TLS files.");
  const port = Number(env.PERTIME_REALTIME_PORT || "8081");
  if (!Number.isInteger(port) || port < 1 || port > 65535) throw new Error("Invalid realtime port.");
  return { development, origins, api, host, port, tls: tlsCert ? {
    cert: readFileSync(tlsCert), key: readFileSync(tlsKey), minVersion: "TLSv1.2",
  } : undefined };
}
function cookieFor(header, role) {
  if (typeof header !== "string" || header.length > 4096) return null;
  const prefix = "pertime_" + role + "=";
  const values = header.split(";").map((part) => part.trim())
    .filter((part) => part.startsWith(prefix)).map((part) => part.slice(prefix.length));
  return values.length === 1 && TOKEN.test(values[0]) ? values[0] : null;
}
function deny(socket, status) {
  const reason = { 401: "Unauthorized", 403: "Forbidden", 429: "Too Many Requests", 503: "Service Unavailable" }[status] || "Bad Request";
  if (socket.writable) socket.end(`HTTP/1.1 ${status} ${reason}\r\nConnection: close\r\nCache-Control: no-store\r\nContent-Length: 0\r\n\r\n`);
  else socket.destroy();
}
async function smallJson(response) {
  if (!response.headers.get("content-type")?.startsWith("application/json") || !response.body) throw new Error("Invalid probe.");
  const reader = response.body.getReader();
  let total = 0, bytes = [];
  try {
    for (;;) {
      const { done, value } = await reader.read();
      if (done) break;
      total += value.byteLength;
      if (total > 256) throw new Error("Oversized probe.");
      bytes.push(Buffer.from(value));
    }
  } finally { await reader.cancel().catch(() => {}); }
  return JSON.parse(Buffer.concat(bytes).toString("utf8"));
}
export function createGateway({ development = false, origins, api, tls, interval = 2500, capacity = 256 }) {
  // Operator-owned upstream and origin map. Never derive an upstream URL, role,
  // account or cookie from a subscriber-controlled query or message.
  const allowed = new Map(Object.entries(origins ?? {}).map(([origin, scope]) => {
    parseOrigin(origin, development);
    if (!Array.isArray(scope) || !scope.length || scope.some((r) => !roles.has(r)) ||
        (!development && scope.length !== 1)) throw new Error("Each HTTPS panel origin has exactly one realtime role.");
    return [origin, new Set(scope)];
  }));
  if (!allowed.size || (!development && !tls)) throw new Error("Explicit realtime origins and production TLS required.");
  const base = parseOrigin(api, development);
  const apiOrigin = base.origin;
  const wss = new WebSocketServer({ noServer: true, maxPayload: 64, perMessageDeflate: false });
  const connections = new Map();
  let active = 0;
  let shutting = false;
  const onHttp = (_req, res) => {
    res.writeHead(404, { "Cache-Control": "no-store" });
    res.end();
  };
  const server = tls ? https.createServer(tls, onHttp) : http.createServer(onHttp);
  server.headersTimeout = 5000;
  server.requestTimeout = 5000;

  async function probe(role, token) {
    try {
      const response = await fetch(`${apiOrigin}/api/v1/realtime/${role}/revision`, {
        headers: { Accept: "application/json", "X-PerTime-Panel": role, Cookie: `pertime_${role}=${token}` },
        cache: "no-store", redirect: "error", signal: AbortSignal.timeout(8000),
      });
      if ([401, 403].includes(response.status)) {
        await response.body?.cancel();
        return [401, null];
      }
      if (response.status !== 200) { await response.body?.cancel(); return [503, null]; }
      const result = await smallJson(response);
      if (Object.keys(result).length !== 1 || typeof result.revision !== "string" || !/^\d{1,20}$/.test(result.revision))
        return [503, null];
      return [200, result.revision];
    } catch { return [503, null]; }
  }

  server.on("upgrade", async (req, socket, head) => {
    socket.on("error", () => {});
    const match = /^\/realtime\/(customer|provider)$/.exec(req.url ?? "");
    const role = match?.[1];
    const origin = req.headers.origin;
    if (shutting || !role || typeof origin !== "string" || !allowed.get(origin)?.has(role) ||
        req.headers.host !== new URL(origin).host || req.headers["sec-websocket-protocol"] ||
        req.headers["sec-fetch-site"] === "cross-site") {
      deny(socket, 403); return;
    }
    const token = cookieFor(req.headers.cookie, role);
    if (!token) { deny(socket, 401); return; }
    const key = createHash("sha256").update(role + ":" + token).digest("hex");
    if (active >= capacity || (connections.get(key) ?? 0) >= 4) {
      deny(socket, 429); return;
    }
    active++;
    connections.set(key, (connections.get(key) ?? 0) + 1);
    let elapsed = false;
    const release = () => {
      if (elapsed) return;
      elapsed = true;
      active--;
      const count = (connections.get(key) ?? 1) - 1;
      if (count > 0) connections.set(key, count); else connections.delete(key);
    };
    socket.once("close", release);
    const [status, initial] = await probe(role, token);
    if (shutting || status !== 200 || socket.destroyed || !socket.writable) {
      if (!socket.destroyed) deny(socket, shutting ? 503 : status);
      release();
      return;
    }
    try {
      wss.handleUpgrade(req, socket, head, (ws) => {
        let version = initial;
        let timer;
        let alive = true;
        let failures = 0;
        let closed = false;
        const stop = () => {
          closed = true;
          clearTimeout(timer);
          release();
        };
        ws.once("close", stop);
        ws.on("error", () => { stop(); ws.terminate(); });
        ws.on("pong", () => { alive = true; });
        // Receive no subscribe/group command, user IDs, or mutation.
        ws.on("message", () => ws.close(1008, "read-only"));
        function signal(message) {
          if (ws.readyState !== WebSocket.OPEN) return;
          if (ws.bufferedAmount > 128) { ws.terminate(); return; }
          ws.send(message, (error) => { if (error) ws.terminate(); });
        }
        signal("sync");
        const tick = async () => {
          if (closed || ws.readyState !== WebSocket.OPEN) return;
          if (!alive) { ws.terminate(); return; }
          const [currentStatus, current] = await probe(role, token);
          // Session/role/account are revalidated before sending a change or
          // heartbeat. Backend unavailability also fails closed.
          if (closed || ws.readyState !== WebSocket.OPEN) return;
          if (currentStatus === 401 || (currentStatus !== 200 && ++failures >= 3)) {
            ws.close(currentStatus === 401 ? 1008 : 1011, "session unavailable");
            const closing = setTimeout(() => ws.terminate(), 2000);
            closing.unref();
            return;
          }
          // Transient backend outage: no invalidation or other application
          // frame is emitted without a fresh successful authorization. Retry
          // a bounded number of times; explicit revocation closes immediately.
          if (currentStatus === 200) {
            failures = 0;
            if (current !== version) { version = current; signal("booking.changed"); }
          }
          alive = false;
          ws.ping();
          timer = setTimeout(tick, interval);
        };
        timer = setTimeout(tick, interval);
      });
    } catch { release(); socket.destroy(); }
  });

  async function close() {
    shutting = true;
    for (const ws of wss.clients) ws.terminate();
    await new Promise((resolve) => server.close(resolve));
    await new Promise((resolve) => wss.close(resolve));
  }
  return { server, close };
}
if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  try {
    const config = configFromEnv(process.env);
    const gateway = createGateway(config);
    gateway.server.listen(config.port, config.host, () => console.log("PerTime realtime ready"));
    for (const name of ["SIGTERM", "SIGINT"]) process.once(name, () => gateway.close().then(() => process.exit(0)));
  } catch {
    // Configuration may be sensitive; avoid logging URLs, cookies or secrets.
    console.error("PerTime realtime configuration invalid");
    process.exitCode = 1;
  }
}
