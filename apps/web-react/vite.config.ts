import { defineConfig } from "vitest/config";
import react from "@vitejs/plugin-react";
export default defineConfig({
  plugins: [react()],
  server: {
    port: 4200,
    proxy: {
      "/api": {
        target: process.env.PERTIME_API_TARGET || "http://127.0.0.1:8080",
        changeOrigin: true,
      },
    },
  },
  test: { environment: "jsdom" },
});
