export interface DueRecord {
  businessId: string;
  serviceName: string;
  effectiveDue: string;
  effectiveDueAtUtc?: string | null;
  remindersEnabled: boolean;
}
const dateOnly = (iso: string) => new Date(`${iso}T12:00:00Z`);
export function upcomingDue<T extends DueRecord>(
  records: T[],
  day: string,
  instant: number,
) {
  return records
    .filter(
      (r) =>
        r.remindersEnabled !== false &&
        (r.effectiveDueAtUtc
          ? Date.parse(r.effectiveDueAtUtc) >= instant
          : r.effectiveDue >= day),
    )
    .sort((a, b) =>
      (a.effectiveDueAtUtc ?? a.effectiveDue).localeCompare(
        b.effectiveDueAtUtc ?? b.effectiveDue,
      ),
    );
}
export function currentWeek<T extends DueRecord>(records: T[], day: string) {
  const end = dateOnly(day);
  end.setUTCDate(end.getUTCDate() + ((5 - end.getUTCDay() + 7) % 7));
  const through = end.toISOString().slice(0, 10);
  return records.filter(
    (r) => r.effectiveDue >= day && r.effectiveDue <= through,
  );
}
export function bookingTone(status: string) {
  return status === "accepted"
    ? "good"
    : status === "pending"
      ? "warn"
      : ["rejected", "cancelled"].includes(status)
        ? "bad"
        : "neutral";
}
export function searchDue<T extends DueRecord>(
  records: T[],
  day: string,
  todayOnly: boolean,
  query: string,
  name: (businessId: string) => string,
) {
  const normalized = (s: string) =>
    s.replace(/ي/g, "ی").replace(/ك/g, "ک").trim().toLowerCase();
  return records.filter(
    (r) =>
      (!todayOnly || r.effectiveDue === day) &&
      normalized(`${name(r.businessId)} ${r.serviceName}`).includes(
        normalized(query),
      ),
  );
}
