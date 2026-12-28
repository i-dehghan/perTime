import { describe, it, expect } from "vitest";
import { bookingTone, currentWeek, upcomingDue, searchDue } from "./home-model";
const row = (
  effectiveDue: string,
  effectiveDueAtUtc?: string,
  remindersEnabled = true,
) => ({
  businessId: "1",
  serviceName: "اصلاح",
  effectiveDue,
  effectiveDueAtUtc,
  remindersEnabled,
});
describe("customer home verified weekly recurrence", () => {
  it("limits upcoming to local date and precise timestamp, filters muted without modifying input", () => {
    const list = [
      row("2026-12-29"),
      row("2026-12-27"),
      row("2026-12-28", "2026-12-28T07:00:00Z"),
      row("2026-12-28", "2026-12-28T15:00:00Z"),
      row("2026-12-30", undefined, false),
    ];
    expect(
      upcomingDue(list, "2026-12-28", Date.parse("2026-12-28T12:00:00Z")).map(
        (x) => x.effectiveDue,
      ),
    ).toEqual(["2026-12-28", "2026-12-29"]);
    expect(list).toHaveLength(5);
  });
  it("Friday is last day of Tehran week; next Saturday excluded", () => {
    expect(
      currentWeek(
        [row("2026-12-28"), row("2027-01-01"), row("2027-01-02")],
        "2026-12-28",
      ).map((x) => x.effectiveDue),
    ).toEqual(["2026-12-28", "2027-01-01"]);
    expect(
      currentWeek([row("2027-01-01"), row("2027-01-02")], "2027-01-01"),
    ).toHaveLength(1);
  });
  it("filters by business and service, local today, Persian normalization and exact statuses", () => {
    expect(
      searchDue(
        [row("2026-12-28"), row("2026-12-29")],
        "2026-12-28",
        true,
        "كسب",
        () => "کسب‌وکار",
      ),
    ).toHaveLength(1);
    expect(bookingTone("pending")).toBe("warn");
    expect(bookingTone("cancelled")).toBe("bad");
    expect(bookingTone("accepted")).toBe("good");
  });
});
