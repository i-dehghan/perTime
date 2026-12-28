import { afterEach, describe, it, expect, vi } from "vitest";
import {
  identity,
  operations,
  ApiError,
  uploadBusinessPhoto,
  removeBusinessPhoto,
} from "./api";
afterEach(() => vi.unstubAllGlobals());
describe("API transport", () => {
  it("uses explicit role-scoped identity writes and same-origin cookies", async () => {
    const fetchMock = vi.fn().mockResolvedValue(
      new Response(JSON.stringify({ role: "provider" }), {
        status: 200,
        headers: { "Content-Type": "application/json" },
      }),
    );
    vi.stubGlobal("fetch", fetchMock);
    expect(
      await identity.post("provider", "/otp/verify", { code: "0123" }),
    ).toEqual({ role: "provider" });
    const [url, opts] = fetchMock.mock.calls[0];
    expect(url).toBe("/api/v1/identity/otp/verify");
    expect(opts.credentials).toBe("same-origin");
    expect(opts.headers["X-PerTime-Panel"]).toBe("provider");
    expect(opts.headers["X-PerTime-Identity"]).toBe("1");
    expect(JSON.parse(opts.body)).toEqual({ code: "0123" });
    expect(opts.cache).toBe("no-store");
  });
  it("separates customer and admin API requests", async () => {
    const fetchMock = vi.fn().mockImplementation(
      async () =>
        new Response("[]", {
          headers: { "Content-Type": "application/json" },
        }),
    );
    vi.stubGlobal("fetch", fetchMock);
    await operations.get("customer", "/customer/businesses");
    await operations.get("admin", "/admin/categories");
    expect(
      fetchMock.mock.calls.map((c) => c[1].headers["X-PerTime-Panel"]),
    ).toEqual(["customer", "admin"]);
  });
  it("does not present HTML fallback as a successful response", async () => {
    vi.stubGlobal(
      "fetch",
      vi
        .fn()
        .mockResolvedValue(
          new Response("<html/>", { headers: { "Content-Type": "text/html" } }),
        ),
    );
    await expect(
      operations.get("customer", "/customer/businesses"),
    ).rejects.toMatchObject({ status: 502 });
  });
  it("returns typed server conflicts", async () => {
    vi.stubGlobal(
      "fetch",
      vi.fn().mockResolvedValue(new Response("", { status: 409 })),
    );
    await expect(
      operations.post("customer", "/customer/businesses/1/bookings", {}),
    ).rejects.toBeInstanceOf(ApiError);
  });
});

it("rejects unsupported image without a network request", async () => {
  const fetchMock = vi.fn();
  vi.stubGlobal("fetch", fetchMock);
  await expect(
    uploadBusinessPhoto(
      "1",
      new File(["not-photo"], "test.txt", { type: "text/plain" }),
    ),
  ).rejects.toThrow();
  expect(fetchMock).not.toHaveBeenCalled();
});

it("removes a photo using the provider role, guarded DELETE and no cached response", async () => {
  const fetchMock = vi
    .fn()
    .mockResolvedValue(new Response(null, { status: 204 }));
  vi.stubGlobal("fetch", fetchMock);
  await removeBusinessPhoto("17");
  const [url, options] = fetchMock.mock.calls[0];
  expect(url).toBe("/api/v1/operations/provider/businesses/17/photo");
  expect(options.method).toBe("DELETE");
  expect(options.headers["X-PerTime-Identity"]).toBe("1");
  expect(options.headers["X-PerTime-Panel"]).toBe("provider");
  expect(options.credentials).toBe("same-origin");
  expect(options.cache).toBe("no-store");
});
