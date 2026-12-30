import { describe, expect, it } from "vitest";
import {
  adminPages,
  filterAdminNavigation,
  normalizeNavigation,
} from "./navigation-model";
describe("administrator navigation parity", () => {
  it("preserves all fourteen registered destinations exactly once", () => {
    expect(adminPages.map((p) => p.path)).toEqual([
      "",
      "users",
      "businesses",
      "categories",
      "services",
      "fields",
      "visits",
      "bookings",
      "notifications",
      "settings",
      "subscriptions",
      "wallets",
      "financial-report",
      "support",
    ]);
    expect(filterAdminNavigation("").map((g) => g.pages.length)).toEqual([
      1, 5, 4, 4,
    ]);
  });
  it("handles Persian and Arabic spelling and ZWNJ", () => {
    expect(normalizeNavigation("كسب و كار")).toBe(
      normalizeNavigation("کسب‌وکار"),
    );
    expect(
      filterAdminNavigation("  کیف پول  ").flatMap((g) =>
        g.pages.map((p) => p.path),
      ),
    ).toEqual(["wallets"]);
    expect(
      filterAdminNavigation("مدیریت کسب و کار").map((g) => g.pages.length),
    ).toEqual([5]);
  });
  it("has an empty result without leaking other links", () => {
    expect(filterAdminNavigation("ناموجود آزمایشی")).toEqual([]);
  });
});
