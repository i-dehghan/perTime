import { describe, expect, it } from "vitest";
import { bookingSocketUrl } from "./BookingRealtime";

describe("booking realtime endpoint", () => {
  it("uses only the authenticated same-origin role", () => {
    const site = { hostname: "customer.example.invalid", host: "customer.example.invalid", protocol: "https:" };
    expect(bookingSocketUrl(site, "customer")).toBe("wss://customer.example.invalid/realtime/customer");
    expect(bookingSocketUrl(site, "provider")).toBe("wss://customer.example.invalid/realtime/provider");
    expect(bookingSocketUrl(site, "admin")).toBeNull();
    expect(bookingSocketUrl({ ...site, protocol: "http:" }, "customer")).toBeNull();
  });
  it("permits explicit loopback development", () => {
    expect(bookingSocketUrl({hostname: "127.0.0.1", host: "127.0.0.1:4201", protocol:"http:"}, "customer"))
      .toBe("ws://127.0.0.1:4201/realtime/customer");
  });
});
