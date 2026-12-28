import { defineConfig } from "vitest/config";
import react from "@vitejs/plugin-react";
import { resolve } from "node:path";
import { readFileSync, writeFileSync } from "node:fs";
import type { IncomingMessage, ServerResponse } from "node:http";
import type { Plugin } from "vite";

const panels = ["customer", "provider", "admin"] as const;
type Panel = typeof panels[number];
const titles = { customer: "پرتایم | مشتریان", provider: "پرتایم | کسب‌وکارها", admin: "پرتایم | مدیریت" };
function panelApiAllowed(path: string, panel: Panel) {
  if (path === "/api/v1/status") return true;
  if (path === "/api/v1/identity/access-mode" || path === "/api/v1/identity/me" ||
      path === "/api/v1/identity/logout" || path === "/api/v1/identity/mobile-format") return true;
  if (panel === "admin" && path === "/api/v1/identity/admin/login") return true;
  if (panel !== "admin" && (path === "/api/v1/identity/otp/request" ||
      path === "/api/v1/identity/otp/verify" || path === `/api/v1/identity/${panel}/register`)) return true;
  return path.startsWith(`/api/v1/operations/${panel}/`);
}
function rolePlugin(panel: Panel): Plugin {
  const middleware = (req: IncomingMessage, res: ServerResponse, next: () => void) => {
    const path = (req.url || "").split("?")[0];
    if (path.startsWith("/api/")) {
      if (!panelApiAllowed(path, panel)) {
        res.statusCode = 404; res.setHeader("Cache-Control", "no-store"); res.end(); return;
      }
      req.headers["x-pertime-panel"] = panel;
    }
    next();
  };
  return {
    name: "pertime-role-panel",
    transformIndexHtml: {
      order: "pre",
      handler: (html: string) => html.replace("/src/main.tsx", `/src/main.${panel}.tsx`)
        .replace("<title>پرتایم</title>", `<title>${titles[panel]}</title>`),
    },
    configureServer(server) { server.middlewares.use(middleware); },
    configurePreviewServer(server) { server.middlewares.use(middleware); },
    writeBundle(options) {
      // Public PWA cache and manifest identity are distinct per panel.
      const dir = resolve(options.dir || `dist/${panel}-panel`);
      const manifestPath = resolve(dir, "manifest.webmanifest");
      const manifest = JSON.parse(readFileSync(manifestPath, "utf8"));
      manifest.name = titles[panel];
      manifest.short_name = titles[panel];
      manifest.id = `/${panel}-panel`;
      manifest.start_url = `/#/login/${panel}`;
      writeFileSync(manifestPath, JSON.stringify(manifest, null, 2) + "\n");
      const workerPath = resolve(dir, "sw.js");
      writeFileSync(workerPath, readFileSync(workerPath, "utf8").replace("pertime-react-shell-v2", `pertime-react-shell-${panel}-v2`));
    },
  };
}

export default defineConfig(({ mode }) => {
  const panel = panels.find(p => p === mode);
  const proxy = {
    "/api": {
      target: process.env.PERTIME_API_TARGET || "http://127.0.0.1:8080",
      changeOrigin: false,
    },
    ...(panel === "admin" ? {} : { "/realtime": {
      target: process.env.PERTIME_REALTIME_TARGET || "ws://127.0.0.1:8081",
      changeOrigin: false,
      ws: true,
    } }),
  };
  return {
    plugins: [react(), ...(panel ? [rolePlugin(panel)] : [])],
    server: { port: panel ? 4201 + panels.indexOf(panel) : 4200, strictPort: !!panel, proxy },
    preview: { port: panel ? 4174 + panels.indexOf(panel) : 4173, strictPort: !!panel, proxy },
    build: { outDir: panel ? `dist/${panel}-panel` : "dist" },
    test: { environment: "jsdom" },
  };
});
