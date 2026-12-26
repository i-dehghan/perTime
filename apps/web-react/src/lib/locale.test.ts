import { describe, it, expect } from "vitest";
import {
  ascii,
  mobile,
  validMobile,
  persianDate,
  gregorian,
  monthDays,
  dayPart,
  fa,
  time,
} from "./locale";
describe("Persian local validation and calendar", () => {
  it("normalizes Persian and Arabic digits and Iranian international prefix", () => {
    expect(mobile("+۹۸ ۹۰۰-۰۰۰-۴۰۰۱")).toBe("09000004001");
    expect(ascii("٠١٢٣۴۵۶۷۸۹")).toBe("0123456789");
  });
  it("rejects invalid local mobile numbers", () => {
    expect(validMobile("0912345678")).toBe(false);
    expect(validMobile("08123456789")).toBe(false);
    expect(validMobile("۰۹۰۰۰۰۰۴۰۰۱")).toBe(true);
  });
  it("round-trips the Jalali new year", () => {
    expect(gregorian(1405, 1, 1)).toBe("2026-03-21");
    expect(persianDate("2026-03-21")).toEqual({ jy: 1405, jm: 1, jd: 1 });
    expect(monthDays(1403, 12)).toBe(30);
  });
  it("labels hours without English AM/PM", () => {
    expect(dayPart("09:00")).toBe("صبح");
    expect(dayPart("14:50")).toBe("ظهر");
    expect(dayPart("23:20")).toBe("شب");
    expect(time("18:05:00")).toBe("۱۸:۰۵");
    expect(fa("0123")).toBe("۰۱۲۳");
  });
});
