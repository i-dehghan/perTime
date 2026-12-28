import { describe, it, expect } from "vitest";
import { activityPlot, statusPlot } from "./dashboard-model";
describe("admin projections", () => {
  it("keeps zero at baseline and computes real weekly totals", () => {
    const p = activityPlot([
      { date: "2026-12-28", visits: 0, bookings: 3 },
      { date: "2026-12-29", visits: 9, bookings: 0 },
    ]);
    expect(p.visits[0].y).toBe(184);
    expect(p.bookings[1].y).toBe(184);
    expect(p.weeklyVisits).toBe(9);
    expect(p.weeklyBookings).toBe(3);
    expect(p.grid.at(-1)?.value).toBe(12);
  });
  it("empty and unclassified cases stay neutral and no percentages are invented", () => {
    expect(activityPlot([]).visitsArea).toBe("");
    expect(statusPlot([], 0).background).toContain("#263651");
    const p = statusPlot([{ label: "accepted", total: 3 }], 6);
    expect(p.segments[0].percent).toBe(50);
    expect(p.background).toContain("#263651 180deg 360deg");
  });
});
