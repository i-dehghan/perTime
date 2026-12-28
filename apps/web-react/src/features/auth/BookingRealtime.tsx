import { useEffect } from "react";
import { useQueryClient } from "@tanstack/react-query";
import type { Role } from "../../lib/api";

export function bookingSocketUrl(location: Pick<Location, "protocol" | "hostname" | "host">, role: Role) {
  if (role === "admin") return null;
  if (location.protocol === "https:") return `wss://${location.host}/realtime/${role}`;
  if (location.protocol === "http:" && ["localhost", "127.0.0.1", "[::1]"].includes(location.hostname))
    return `ws://${location.host}/realtime/${role}`;
  return null;
}

/**
 * One native WebSocket per authenticated panel. The invalidation carries no
 * account, booking, business or notification data; existing authorized
 * queries re-read server state, including on initial connect/reconnect.
 */
export function BookingRealtime({ role, accountId }: { role: Role; accountId: string }) {
  const qc = useQueryClient();
  useEffect(() => {
    const url = bookingSocketUrl(window.location, role);
    if (!url || !("WebSocket" in window)) return;
    let disposed = false;
    let socket: WebSocket | null = null;
    let timer: ReturnType<typeof setTimeout>;
    let attempts = 0;
    let invalidationTimer: ReturnType<typeof setTimeout> | null = null;

    function invalidateRole() {
      if (disposed || invalidationTimer !== null) return;
      invalidationTimer = setTimeout(() => {
        invalidationTimer = null;
        if (!disposed) void qc.invalidateQueries({ queryKey: [role] });
      }, 100);
    }
    function reconnect() {
      if (disposed) return;
      const delay = Math.min(30_000, 1000 * 2 ** Math.min(attempts++, 5));
      timer = setTimeout(connect, delay);
    }
    function connect() {
      if (disposed) return;
      try {
        socket = new WebSocket(url!);
      } catch {
        reconnect(); return;
      }
      const current = socket;
      current.onopen = () => { if (!disposed) attempts = 0; };
      current.onmessage = event => {
        if (!disposed && current === socket && (event.data === "booking.changed" || event.data === "sync"))
          invalidateRole();
      };
      current.onclose = event => {
        if (disposed || current !== socket) return;
        // A revoked/expired credential closes the stream. A reconnecting
        // client also rechecks identity because browser handshakes hide 401.
        // Recheck identity on the first failure or explicit revocation, not on
        // every backoff attempt while a local gateway is intentionally offline.
        // A successful reconnect emits sync and revalidates the scoped queries.
        if (event.code === 1008 || attempts === 0) void qc.invalidateQueries({ queryKey: [role, "identity"] });
        if (event.code !== 1008) reconnect();
      };
    }
    connect();
    return () => {
      disposed = true;
      clearTimeout(timer);
      if (invalidationTimer !== null) clearTimeout(invalidationTimer);
      if (socket) {
        socket.onopen = socket.onmessage = socket.onclose = null;
        socket.close();
      }
    };
  }, [qc, role, accountId]);
  return null;
}
