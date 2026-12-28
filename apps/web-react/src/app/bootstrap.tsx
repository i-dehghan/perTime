import React, { type ReactElement } from "react";
import { createRoot } from "react-dom/client";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { HashRouter } from "react-router-dom";
import type { Role } from "../lib/api";
import "vazirmatn/Vazirmatn-Variable-font-face.css";
import "./styles.css";
import "./fixed-panel.css";

export function bootstrap(element: ReactElement, role?: Role) {
  if (role) document.documentElement.dataset.panel = role;
  const queryClient = new QueryClient({
    defaultOptions: {
      queries: {
        staleTime: 15_000,
        refetchOnWindowFocus: true,
        gcTime: 120_000,
        retry: 1,
      },
      mutations: { retry: false },
    },
  });
  createRoot(document.getElementById("root")!).render(
    <React.StrictMode>
      <QueryClientProvider client={queryClient}>
        <HashRouter>{element}</HashRouter>
      </QueryClientProvider>
    </React.StrictMode>,
  );
  if (import.meta.env.PROD && "serviceWorker" in navigator)
    void navigator.serviceWorker.register("/sw.js");
}
