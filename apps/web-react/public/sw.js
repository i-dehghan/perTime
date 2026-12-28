// Public app shell only. Never cache /api, private photos or authenticated data.
const CACHE = "pertime-react-shell-v2";
const PUBLIC = new Set([
  "/manifest.webmanifest",
  "/customer-splash-mark.svg",
  "/customer-splash-wordmark.svg",
  "/icons/pertime-192.png",
  "/icons/pertime-512.png",
]);
const isAsset = (path) =>
  PUBLIC.has(path) || /^\/assets\/[^/]+\.(js|css|woff2?)$/.test(path);
async function publicResponse(request) {
  return fetch(request, { credentials: "omit", cache: "no-cache" });
}
self.addEventListener("install", (event) =>
  event.waitUntil(
    (async () => {
      const cache = await caches.open(CACHE);
      const response = await publicResponse("/");
      if (
        response.ok &&
        response.headers.get("content-type")?.includes("text/html")
      ) {
        await cache.put("/", response.clone());
        const html = await response.text();
        const assets = [
          ...html.matchAll(/(?:src|href)=["'](\/assets\/[^"']+)["']/g),
        ]
          .map((m) => m[1])
          .filter(isAsset);
        await Promise.all(
          [...new Set([...PUBLIC, ...assets])].map(async (path) => {
            try {
              const file = await publicResponse(path);
              if (file.ok) {
                await cache.put(path, file.clone());
                if (path.endsWith(".css")) {
                  const css = await file.text();
                  const fonts = [
                    ...css.matchAll(
                      /url\(["']?(\/assets\/[^)"']+\.woff2?)["']?\)/g,
                    ),
                  ].map((m) => m[1]);
                  await Promise.all(
                    [...new Set(fonts)].filter(isAsset).map(async (font) => {
                      const f = await publicResponse(font);
                      if (f.ok) await cache.put(font, f);
                    }),
                  );
                }
              }
            } catch {
              /* Install the public shell even if optional assets fail. */
            }
          }),
        );
      }
      await self.skipWaiting();
    })(),
  ),
);
self.addEventListener("activate", (event) =>
  event.waitUntil(
    (async () => {
      for (const key of await caches.keys())
        if (key.startsWith("pertime-react-shell-") && key !== CACHE)
          await caches.delete(key);
      await self.clients.claim();
    })(),
  ),
);
self.addEventListener("fetch", (event) => {
  const url = new URL(event.request.url);
  if (
    event.request.method !== "GET" ||
    url.origin !== self.location.origin ||
    url.pathname.startsWith("/api/")
  )
    return;
  if (event.request.mode === "navigate" && url.pathname === "/") {
    event.respondWith(
      (async () => {
        const cache = await caches.open(CACHE);
        try {
          const res = await publicResponse("/");
          if (res.ok && res.headers.get("content-type")?.includes("text/html"))
            await cache.put("/", res.clone());
          return res;
        } catch {
          const shell = await cache.match("/", { ignoreVary: true });
          return shell ?? Response.error();
        }
      })(),
    );
    return;
  }
  if (!isAsset(url.pathname)) return;
  event.respondWith(
    (async () => {
      const cache = await caches.open(CACHE),
        hit = await cache.match(url.pathname, { ignoreVary: true });
      if (hit) return hit;
      const res = await publicResponse(event.request);
      if (res.ok) await cache.put(url.pathname, res.clone());
      return res;
    })(),
  );
});

// Generic reminder only; no appointment details or identity are exposed on a lock screen.
self.addEventListener("push", (event) => {
  event.waitUntil(
    self.registration.showNotification("پرتایم", {
      body: "زمان یکی از نوبت‌های شما نزدیک است. برای جزئیات وارد حساب شوید.",
      icon: "/icons/pertime-192.png",
      tag: "pertime-appointment-reminder",
    }),
  );
});
self.addEventListener("notificationclick", (event) => {
  event.notification.close();
  event.waitUntil(self.clients.openWindow("/#/customer/appointments"));
});
