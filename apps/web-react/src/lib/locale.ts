import { toGregorian, toJalaali, jalaaliMonthLength } from "jalaali-js";
export const fa = (n: number | string) =>
  String(n).replace(/\d/g, (d) => "۰۱۲۳۴۵۶۷۸۹"[+d]);
export const ascii = (s: string) =>
  s
    .replace(/[۰-۹]/g, (c) => String("۰۱۲۳۴۵۶۷۸۹".indexOf(c)))
    .replace(/[٠-٩]/g, (c) => String("٠١٢٣٤٥٦٧٨٩".indexOf(c)));
export const mobile = (s: string) =>
  ascii(s)
    .replace(/[\s-]/g, "")
    .replace(/^(?:\+98|0098|98)(?=9)/, "0");
export const validMobile = (s: string) => /^09\d{9}$/.test(mobile(s));
export const jalali = (s: string) => {
  const d = new Date(s.length === 10 ? s + "T12:00:00+03:30" : s);
  return Number.isNaN(+d)
    ? "—"
    : new Intl.DateTimeFormat("fa-IR-u-ca-persian", {
        dateStyle: "medium",
        timeZone: "Asia/Tehran",
      }).format(d);
};
export const today = () =>
  new Intl.DateTimeFormat("en-CA", {
    timeZone: "Asia/Tehran",
    year: "numeric",
    month: "2-digit",
    day: "2-digit",
  }).format(new Date());
export const time = (s: string) => fa(s.slice(0, 5));
export const dayPart = (s: string) => {
  const h = Number(s.slice(0, 2));
  return h < 12 ? "صبح" : h < 16 ? "ظهر" : h < 20 ? "عصر" : "شب";
};
export const ymd = (y: number, m: number, d: number) =>
  `${String(y).padStart(4, "0")}-${String(m).padStart(2, "0")}-${String(d).padStart(2, "0")}`;
export const persianDate = (iso: string) => {
  const [y, m, d] = iso.split("-").map(Number);
  return toJalaali(y, m, d);
};
export const gregorian = (y: number, m: number, d: number) => {
  const g = toGregorian(y, m, d);
  return ymd(g.gy, g.gm, g.gd);
};
export const monthDays = jalaaliMonthLength;
export const statusLabel = (value: string) =>
  (
    ({
      pending: "در انتظار تأیید",
      accepted: "تأیید شده",
      granted: "رضایت تأیید شده",
      rejected: "رد شده",
      revoked: "رضایت لغو شد",
      cancelled: "لغو شده",
      registered: "ثبت شده",
      incomplete: "ناقص",
      active: "فعال",
      inactive: "غیرفعال",
      read: "خوانده شده",
      unread: "خوانده نشده",
      customer: "مشتری",
      provider: "کسب‌وکار",
      admin: "مدیر",
    }) as Record<string, string>
  )[value] ?? value;

export const localTime = (instant: string) =>
  new Intl.DateTimeFormat("fa-IR", {
    timeZone: "Asia/Tehran",
    hour: "2-digit",
    minute: "2-digit",
    hour12: false,
  }).format(new Date(instant));
