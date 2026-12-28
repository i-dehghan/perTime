import { describe, it, expect } from "vitest";
import { scheduledSlots, type Options } from "./Booking";
const config: Options = {
  services: [],
  slotMinutes: 30,
  isMuted: false,
  holidays: [],
  workIntervals: [
    { weekday: 0, ordinal: 1, start: "10:00", end: "11:15" },
    { weekday: 0, ordinal: 2, start: "13:00", end: "14:00" },
  ],
};
describe("booking slots", () => {
  it("uses configured half-hour slots and excludes gaps and partial intervals", () =>
    expect(scheduledSlots(config, "2026-03-21")).toEqual([
      { start: "10:00", end: "10:30" },
      { start: "10:30", end: "11:00" },
      { start: "13:00", end: "13:30" },
      { start: "13:30", end: "14:00" },
    ]));
  it("keeps the start grid separate from a 45-minute service duration", () => {
    expect(
      scheduledSlots(
        {
          ...config,
          services: [{ id: "1", name: "Service", durationMinutes: 45 }],
        },
        "2026-03-21",
        "1",
      ),
    ).toEqual([
      { start: "10:00", end: "10:45" },
      { start: "10:30", end: "11:15" },
      { start: "13:00", end: "13:45" },
    ]);
  });
  it("displays no holiday slots", () =>
    expect(
      scheduledSlots({ ...config, holidays: ["2026-03-21"] }, "2026-03-21"),
    ).toEqual([]));
});
