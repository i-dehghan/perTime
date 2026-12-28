export interface DailyActivity {
  date: string;
  visits: number;
  bookings: number;
}
export interface StatusCount {
  label: string;
  total: number;
}

const CHART = { left: 44, right: 620, top: 20, bottom: 184 } as const;

export function activityPlot(series: readonly DailyActivity[]) {
  const max = Math.max(
    0,
    ...series.flatMap((day) => [day.visits, day.bookings]),
  );
  // Integer counts and readable grid ticks; no fabricated series for an empty response.
  const step = Math.max(1, Math.ceil(max / 4));
  const ceiling = step * 4;
  const x = (index: number) =>
    series.length > 1
      ? CHART.left + (index * (CHART.right - CHART.left)) / (series.length - 1)
      : (CHART.left + CHART.right) / 2;
  const y = (value: number) =>
    CHART.bottom - (value / ceiling) * (CHART.bottom - CHART.top);
  const points = (kind: "visits" | "bookings") =>
    series.map((day, i) => ({
      x: x(i),
      y: y(day[kind]),
      value: day[kind],
      date: day.date,
    }));
  const visits = points("visits"),
    bookings = points("bookings");
  const line = (values: ReturnType<typeof points>) =>
    values.map((point) => `${point.x},${point.y}`).join(" ");
  return {
    visits,
    bookings,
    visitsLine: line(visits),
    bookingsLine: line(bookings),
    visitsArea: visits.length
      ? `${visits[0].x},${CHART.bottom} ${line(visits)} ${visits.at(-1)!.x},${CHART.bottom}`
      : "",
    grid: Array.from({ length: 5 }, (_, i) => ({
      value: i * step,
      y: y(i * step),
    })),
    weeklyVisits: series.reduce((sum, day) => sum + day.visits, 0),
    weeklyBookings: series.reduce((sum, day) => sum + day.bookings, 0),
  };
}

const STATUS_COLORS: Readonly<Record<string, string>> = {
  pending: "#f5bc68",
  accepted: "#5bd7af",
  rejected: "#fa8ba1",
  cancelled: "#9a9fc3",
};

export function statusPlot(counts: readonly StatusCount[], total: number) {
  // A neutral remainder represents unclassified bookings; do not imply a
  // percentage if there is no denominator or scale an incomplete response to 100%.
  const segments = counts.map((entry) => ({
    ...entry,
    color: STATUS_COLORS[entry.label] ?? "#8298c2",
    percent: total > 0 ? Math.round((entry.total / total) * 100) : 0,
  }));
  let offset = 0;
  const stops: string[] = [];
  if (total > 0) {
    for (const segment of segments) {
      const next = Math.min(
        360,
        offset + (360 * Math.max(0, segment.total)) / total,
      );
      if (next > offset) stops.push(`${segment.color} ${offset}deg ${next}deg`);
      offset = next;
    }
  }
  if (offset < 360) stops.push(`#263651 ${offset}deg 360deg`);
  return {
    segments,
    background: `conic-gradient(${stops.join(",")})`,
  };
}
