import { chromium } from "playwright";
import assert from "node:assert/strict";
const base = process.env.PERTIME_TEST_URL || "http://127.0.0.1:4173";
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
try {
  const ctx = await browser.newContext({
      viewport: { width: 400, height: 860 },
    }),
    page = await ctx.newPage();
  await page.goto(base);
  await page.getByText("به پرتایم خوش آمدید", { exact: true }).waitFor();
  await page.waitForFunction(
    () => navigator.serviceWorker?.controller != null,
    {},
    { timeout: 20000 },
  );
  const cached = await page.evaluate(async () => {
    const c = await caches.open("pertime-react-shell-v2");
    return (await c.keys()).map((r) => new URL(r.url).pathname);
  });
  assert.ok(cached.includes("/"));
  assert.ok(cached.includes("/manifest.webmanifest"));
  assert.ok(cached.some((p) => p.startsWith("/assets/") && p.endsWith(".js")));
  assert.ok(cached.some((p) => p.endsWith(".woff2")));
  assert.ok(cached.every((p) => !p.startsWith("/api/")));
  page.on("requestfailed", (r) =>
    console.log("PWA request failed", r.url(), r.failure()?.errorText),
  );
  page.on("pageerror", (e) => console.log("PWA page error", e.message));
  console.log("Public cache", cached);
  await ctx.setOffline(true);
  const response = await page.reload();
  console.log(
    "Offline navigation",
    response?.status(),
    response?.fromServiceWorker(),
  );
  await page
    .getByText("به پرتایم خوش آمدید", { exact: true })
    .waitFor({ timeout: 15000 });
  assert.equal(
    await page.getByText("به پرتایم خوش آمدید", { exact: true }).count(),
    1,
  );
  console.log(
    "PASS production PWA public root shell offline, static assets cached, no API cache",
  );
} finally {
  await browser.close();
}
