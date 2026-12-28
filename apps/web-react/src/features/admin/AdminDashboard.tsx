import { useId } from "react";
import { Link } from "react-router-dom";
import {
  Users,
  Store,
  CalendarDays,
  ClipboardList,
  RefreshCw,
  ArrowLeft,
  BarChart3,
} from "lucide-react";
import { useApi } from "../../lib/query";
import { fa, jalali, statusLabel } from "../../lib/locale";
import { Empty, ErrorBox, Badge, Button } from "../shared/ui";
import {
  activityPlot,
  statusPlot,
  type DailyActivity,
  type StatusCount,
} from "./dashboard-model";
import "./admin-dashboard.css";
interface Summary {
  customers: number;
  businesses: number;
  visits: number;
  bookings: number;
  series: DailyActivity[];
  statuses: StatusCount[];
  cities: StatusCount[];
  recent: {
    id: string;
    name: string;
    detail: string;
    status: string;
    date?: string;
  }[];
}
const number = new Intl.NumberFormat("fa-IR");
const bookingTone = (status: string) =>
  status === "accepted"
    ? "good"
    : status === "pending"
      ? "warn"
      : ["rejected", "cancelled"].includes(status)
        ? "bad"
        : "neutral";
export function AdminDashboard() {
  const q = useApi<Summary>("admin", "/admin/summary");
  const s = q.data;
  return (
    <div className="admin-dashboard-parity" aria-busy={q.isFetching}>
      <header className="dashboard-heading">
        <div>
          <p>پنل مدیریت / داشبورد</p>
          <h1>داشبورد مدیریت</h1>
          <span>مدیریت و مشاهده وضعیت پرتایم</span>
        </div>
        <Button
          className="primary dashboard-refresh"
          busy={q.isFetching}
          onClick={() => void q.refetch()}
        >
          <RefreshCw size={17} /> به‌روزرسانی
        </Button>
      </header>
      {q.isPending ? (
        <DashboardLoading />
      ) : q.isError && !s ? (
        <ErrorBox error={q.error} retry={() => void q.refetch()} />
      ) : s ? (
        <>
          <div className="dashboard-overview">
            <div>
              <small>● نمای کلی سامانه</small>
              <h2>وضعیت پرتایم در یک نگاه</h2>
            </div>
            <span>آمار ثبت‌شده در سامانه</span>
          </div>
          {q.isError && (
            <ErrorBox error={q.error} retry={() => void q.refetch()} />
          )}
          <section className="dashboard-metrics" aria-label="آمار کل سامانه">
            {(
              [
                [Users, "مشتریان", s.customers, "users"],
                [Store, "کسب‌وکارها", s.businesses, "businesses"],
                [ClipboardList, "مراجعات", s.visits, "visits"],
                [CalendarDays, "نوبت‌ها", s.bookings, "bookings"],
              ] as const
            ).map(([Icon, label, value, key]) => (
              <Link
                className="dashboard-metric"
                key={key}
                data-metric={key}
                to={`/admin/${key}`}
              >
                <span className="dashboard-metric-head">
                  <span className="dashboard-metric-icon">
                    <Icon size={20} />
                  </span>
                  <small>{label}</small>
                </span>
                <strong>{number.format(value)}</strong>
                <span className="metric-link">
                  مشاهده جزئیات <ArrowLeft size={17} />
                </span>
              </Link>
            ))}
          </section>
          <ActivityChart series={s.series} />
          <div className="dashboard-overview">
            <h2>گزارش‌ها و توزیع فعالیت‌ها</h2>
            <span>کل داده‌های ثبت‌شده</span>
          </div>
          <div className="dashboard-reports">
            <StatusReport total={s.bookings} statuses={s.statuses} />
            <CitiesReport cities={s.cities} />
          </div>
          <section className="dashboard-panel dashboard-activity">
            <div className="dashboard-widget-heading">
              <div>
                <small>آخرین داده‌های ثبت‌شده</small>
                <h2>فعالیت‌های اخیر</h2>
              </div>
              <Link to="/admin/bookings">
                همه نوبت‌ها <ArrowLeft size={15} />
              </Link>
            </div>
            {s.recent.length > 0 && (
              <p className="dashboard-scroll-hint">
                برای دیدن ستون‌های بیشتر، جدول را به صورت افقی پیمایش کنید.
              </p>
            )}
            {s.recent.length ? (
              <div
                className="table-wrap"
                role="region"
                tabIndex={0}
                aria-label="جدول فعالیت‌های اخیر"
              >
                <table>
                  <thead>
                    <tr>
                      {["خدمت", "کسب‌وکار", "تاریخ نوبت", "وضعیت"].map((h) => (
                        <th key={h} scope="col">
                          {h}
                        </th>
                      ))}
                    </tr>
                  </thead>
                  <tbody>
                    {s.recent.map((r) => (
                      <tr key={r.id}>
                        <td>{r.name}</td>
                        <td>{r.detail}</td>
                        <td>{r.date ? jalali(r.date) : "—"}</td>
                        <td>
                          <Badge tone={bookingTone(r.status)}>
                            {statusLabel(r.status)}
                          </Badge>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            ) : (
              <Empty>هنوز نوبتی ثبت نشده است.</Empty>
            )}
          </section>
        </>
      ) : (
        <Empty />
      )}
    </div>
  );
}
function ActivityChart({ series }: { series: DailyActivity[] }) {
  const p = activityPlot(series),
    gradient = useId();
  return (
    <section
      className="dashboard-panel dashboard-trend"
      aria-label="روند فعالیت در هفت روز"
    >
      <div className="dashboard-chart">
        <div className="dashboard-widget-heading">
          <div>
            <small>۷ روز گذشته</small>
            <h2>روند فعالیت</h2>
          </div>
          <div className="dashboard-legend">
            <span>مراجعات</span>
            <span>نوبت‌ها</span>
          </div>
        </div>
        {series.length ? (
          <>
            <svg
              className="dashboard-line-chart"
              viewBox="0 0 640 200"
              role="img"
              aria-label="نمودار تعداد مراجعات و نوبت‌ها در هفت روز"
            >
              <defs>
                <linearGradient id={gradient} x1="0%" x2="0%" y1="0%" y2="100%">
                  <stop offset="0%" stopColor="#b982fc" stopOpacity=".3" />
                  <stop offset="100%" stopColor="#b982fc" stopOpacity="0" />
                </linearGradient>
              </defs>
              {p.grid.map((t) => (
                <g key={t.value}>
                  <line
                    x1="44"
                    x2="620"
                    y1={t.y}
                    y2={t.y}
                    stroke="#304058"
                    strokeDasharray="4 5"
                  />
                  <text x="34" y={t.y + 4} textAnchor="end">
                    {number.format(t.value)}
                  </text>
                </g>
              ))}
              <polygon points={p.visitsArea} fill={`url(#${gradient})`} />
              <polyline
                points={p.visitsLine}
                stroke="#b982fc"
                strokeWidth="2.8"
                strokeLinecap="round"
                strokeLinejoin="round"
                fill="none"
              />
              <polyline
                points={p.bookingsLine}
                stroke="#40d5ec"
                strokeWidth="2.8"
                strokeLinecap="round"
                strokeLinejoin="round"
                fill="none"
              />
              {[p.visits, p.bookings].map((points, i) =>
                points.map((point) => (
                  <circle
                    key={i + point.date}
                    cx={point.x}
                    cy={point.y}
                    r="3.5"
                    fill={i ? "#40d5ec" : "#b982fc"}
                  >
                    <title>
                      {jalali(point.date)}: {number.format(point.value)}{" "}
                      {i ? "نوبت" : "مراجعه"}
                    </title>
                  </circle>
                )),
              )}
            </svg>
            <div
              className="dashboard-chart-labels"
              style={{
                gridTemplateColumns: `repeat(${series.length},minmax(0,1fr))`,
              }}
            >
              {series.map((d) => (
                <small key={d.date}>
                  {new Intl.DateTimeFormat("fa-IR-u-ca-persian", {
                    day: "numeric",
                    month: "short",
                    timeZone: "Asia/Tehran",
                  }).format(new Date(d.date + "T12:00:00+03:30"))}
                </small>
              ))}
            </div>
            <details className="dashboard-chart-details">
              <summary>مشاهده اعداد نمودار</summary>
              <div
                className="table-wrap"
                role="region"
                aria-label="اعداد نمودار"
                tabIndex={0}
              >
                <table>
                  <thead>
                    <tr>
                      <th>تاریخ</th>
                      <th>مراجعات</th>
                      <th>نوبت‌ها</th>
                    </tr>
                  </thead>
                  <tbody>
                    {series.map((d) => (
                      <tr key={d.date}>
                        <td>{jalali(d.date)}</td>
                        <td>{number.format(d.visits)}</td>
                        <td>{number.format(d.bookings)}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </details>
          </>
        ) : (
          <Empty>هنوز داده‌ای ثبت نشده است.</Empty>
        )}
      </div>
      <div className="dashboard-side-metrics">
        <article>
          <span>۷ روز گذشته</span>
          <small>تعداد مراجعات</small>
          <strong>{number.format(p.weeklyVisits)}</strong>
          <Link to="/admin/visits">مشاهده مراجعات</Link>
        </article>
        <article>
          <span>۷ روز گذشته</span>
          <small>تعداد نوبت‌ها</small>
          <strong>{number.format(p.weeklyBookings)}</strong>
          <Link to="/admin/bookings">مشاهده نوبت‌ها</Link>
        </article>
      </div>
    </section>
  );
}
function StatusReport({
  statuses,
  total,
}: {
  statuses: StatusCount[];
  total: number;
}) {
  const p = statusPlot(statuses, total);
  return (
    <section className="dashboard-panel">
      <div className="dashboard-widget-heading">
        <div>
          <small>کل دوره‌ها</small>
          <h2>وضعیت نوبت‌ها</h2>
        </div>
        <CalendarDays size={20} />
      </div>
      <div
        className="dashboard-donut"
        style={{ background: p.background }}
        aria-label={`کل نوبت‌ها ${number.format(total)}`}
        role="img"
      >
        <strong>{number.format(total)}</strong>
        <small>کل نوبت‌ها</small>
      </div>
      {p.segments.length ? (
        p.segments.map((item) => (
          <div className="dashboard-report-row" key={item.label}>
            <span>
              <i style={{ background: item.color }} />
              {statusLabel(item.label)}
            </span>
            <b>
              {number.format(item.total)}{" "}
              <small>{number.format(item.percent)}٪</small>
            </b>
          </div>
        ))
      ) : (
        <Empty>نوبتی ثبت نشده است.</Empty>
      )}
    </section>
  );
}
function CitiesReport({ cities }: { cities: StatusCount[] }) {
  const total = cities.reduce((n, c) => n + c.total, 0);
  return (
    <section className="dashboard-panel">
      <div className="dashboard-widget-heading">
        <div>
          <small>بر اساس موقعیت ثبت‌شده</small>
          <h2>توزیع کسب‌وکارها بر اساس شهر</h2>
        </div>
        <BarChart3 size={20} />
      </div>
      {cities.length ? (
        [...cities]
          .sort((a, b) => b.total - a.total)
          .map((c) => (
            <div className="dashboard-city-row" key={c.label}>
              <span>{c.label || "نامشخص"}</span>
              <div className="dashboard-progress">
                <span
                  style={{
                    width: total ? (c.total / total) * 100 + "%" : "0%",
                  }}
                />
              </div>
              <b>{number.format(c.total)}</b>
              <small>
                {fa(total ? Math.round((c.total / total) * 100) : 0)}٪
              </small>
            </div>
          ))
      ) : (
        <Empty>کسب‌وکاری ثبت نشده است.</Empty>
      )}
    </section>
  );
}
function DashboardLoading() {
  return (
    <div
      role="status"
      aria-label="در حال دریافت اطلاعات داشبورد"
      className="dashboard-loading"
    >
      <div className="dashboard-metrics">
        {[1, 2, 3, 4].map((n) => (
          <div className="skeleton" key={n} />
        ))}
      </div>
      <div className="skeleton dashboard-chart-skeleton" />
    </div>
  );
}
