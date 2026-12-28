import { useState } from "react";
import { Link, useSearchParams } from "react-router-dom";
import { CalendarDays, Clock, ChevronLeft, Filter, Store } from "lucide-react";
import { upcomingDue, currentWeek, searchDue, bookingTone } from "./home-model";
import "./customer-parity.css";
import { useApi, useWrite } from "../../lib/query";
import { type Business, id } from "../../lib/api";
import {
  fa,
  jalali,
  today,
  time,
  statusLabel,
  localTime,
} from "../../lib/locale";
import {
  Avatar,
  Badge,
  Button,
  Empty,
  ErrorBox,
  Field,
  Heading,
  NavRow,
  PersianDatePicker,
  QueryState,
  SearchField,
} from "../shared/ui";
interface Recurring {
  businessId: string;
  visitId: string;
  serviceId: string;
  serviceName: string;
  visitedOn: string;
  effectiveDueAtUtc?: string | null;
  effectiveDue: string;
  providerDue: string;
  customerOverride: string | null;
  remindersEnabled: boolean;
  weekdays: number;
  leadDays: number | null;
}
interface Visit {
  id: string;
  serviceName: string;
  visitedOn: string;
  providerDue: string;
  providerDueAtUtc?: string | null;
  visitedAtUtc?: string | null;
  customFields?: { id: string; label: string; value: string }[];
}
export function CustomerHome() {
  const recurring = useApi<Recurring[]>("customer", "/customer/recurring"),
    businesses = useApi<Business[]>("customer", "/customer/businesses");
  const [search, setSearch] = useState(""),
    [todayOnly, setTodayOnly] = useState(false),
    [filters, setFilters] = useState(false);
  const now = new Date(),
    day = today();
  const dateLabel = new Intl.DateTimeFormat("fa-IR-u-ca-persian", {
    weekday: "long",
    day: "numeric",
    month: "long",
    timeZone: "Asia/Tehran",
  }).format(now);
  const name = (businessId: string) =>
    businesses.data?.find((b) => String(b.id) === String(businessId))?.name ??
    "";
  return (
    <div className="customer-home-parity">
      <RecentBookings />
      <QueryState query={recurring}>
        {(rows) => {
          const upcoming = upcomingDue(rows, day, +now),
            week = currentWeek(upcoming, day),
            services = [...new Set(week.map((r) => r.serviceName))];
          const shown = searchDue(upcoming, day, todayOnly, search, name);
          return (
            <>
              <section className="weekly-due" aria-label="موعدهای این هفته">
                <div className="weekly-ring">
                  <img
                    className="week-art"
                    src="/figma/customer-week-ring.svg"
                    width="334"
                    height="331"
                    alt=""
                  />
                  {[
                    [17, 18],
                    [82, 18],
                    [5, 50],
                    [94, 50],
                    [17, 79],
                    [82, 79],
                    [50, 94],
                  ].map(([x, y]) => (
                    <img
                      key={`${x}-${y}`}
                      className="week-marker"
                      src="/figma/weekday-marker.svg"
                      alt=""
                      style={{ left: x + "%", top: y + "%" }}
                    />
                  ))}
                  <div className="week-ring-content">
                    <strong>موعد مراجعه‌های این هفته</strong>
                    <span>{dateLabel}</span>
                    <small>{fa(week.length)} موعد فعال</small>
                    <button
                      className="secondary"
                      aria-pressed={todayOnly}
                      onClick={() => setTodayOnly(!todayOnly)}
                    >
                      {todayOnly ? "مشاهده همه موعدها" : "مشاهده موعد امروز"}
                    </button>
                  </div>
                  <span className="week-count">
                    {fa(services.length)} سرویس
                  </span>
                </div>
                {!!services.length && (
                  <div className="chips wrap week-chips">
                    {services.map((service) => (
                      <button
                        key={service}
                        aria-pressed={search === service}
                        className={search === service ? "selected" : ""}
                        onClick={() =>
                          setSearch(search === service ? "" : service)
                        }
                      >
                        {service}
                      </button>
                    ))}
                  </div>
                )}
              </section>
              <div className="row spread home-section-heading">
                <h2>وقت‌های من</h2>
                <span>{fa(shown.length)} موعد</span>
              </div>
              <div className="due-search-row">
                <SearchField
                  value={search}
                  onChange={setSearch}
                  placeholder="جستجوی موعدها"
                />
                <button
                  className="secondary due-filter"
                  aria-label="فیلتر موعدها"
                  aria-expanded={filters}
                  onClick={() => setFilters(!filters)}
                >
                  <Filter size={20} />
                </button>
              </div>
              {filters && (
                <div className="chips wrap">
                  <button
                    aria-pressed={!todayOnly}
                    className={!todayOnly ? "selected" : ""}
                    onClick={() => setTodayOnly(false)}
                  >
                    همه موعدها
                  </button>
                  <button
                    aria-pressed={todayOnly}
                    className={todayOnly ? "selected" : ""}
                    onClick={() => setTodayOnly(true)}
                  >
                    امروز
                  </button>
                </div>
              )}
              {shown.length ? (
                shown.map((r) => {
                  const b = businesses.data?.find(
                    (b) => String(b.id) === String(r.businessId),
                  );
                  return (
                    <article className="card home-due-card" key={r.visitId}>
                      <BusinessAvatar business={b} />
                      <div className="home-due-copy">
                        <Link
                          to={`/customer/details?business=${id(r.businessId)}`}
                        >
                          <strong>{b?.name || r.serviceName}</strong>
                        </Link>
                        {b?.categoryName && <small>{b.categoryName}</small>}
                        <p>
                          موعد مراجعه: {jalali(r.effectiveDue)}{" "}
                          {r.effectiveDueAtUtc &&
                            localTime(r.effectiveDueAtUtc)}
                        </p>
                        <Badge>{r.serviceName}</Badge>
                      </div>
                      <Link
                        className="due-detail"
                        aria-label={`مشاهده جزئیات ${b?.name ?? r.serviceName}`}
                        to={`/customer/details?business=${id(r.businessId)}`}
                      >
                        <ChevronLeft size={20} />
                      </Link>
                    </article>
                  );
                })
              ) : (
                <Empty>موعد فعالی وجود ندارد.</Empty>
              )}
              <p className="muted home-hint">
                موعدهای مراجعه آینده از تاریخچه خدمات محاسبه می‌شوند؛ این‌ها
                نوبت رزروشده نیستند.
              </p>
            </>
          );
        }}
      </QueryState>
      <div className="row spread home-section-heading">
        <h2>کسب‌وکارهای من</h2>
        <Link to="/customer/businesses">همه</Link>
      </div>
      <QueryState query={businesses}>
        {(rows) =>
          rows.length ? (
            rows.map((b) => (
              <NavRow
                label={b.name}
                key={b.id}
                to={`/customer/details?business=${id(b.id)}`}
                icon={<Store size={20} />}
              />
            ))
          ) : (
            <Empty>
              <Link to="/customer/relationships">عضویت در کسب‌وکار</Link>
            </Empty>
          )
        }
      </QueryState>
      <nav className="home-shortcuts" aria-label="دسترسی سریع">
        <Link to="/customer/relationships">درخواست‌های عضویت و ارتباط</Link>
        <Link to="/customer/appointments">نوبت‌های من</Link>
        <Link to="/customer/notifications">اعلان‌ها و یادآوری</Link>
      </nav>
    </div>
  );
}
function BusinessAvatar({ business }: { business?: Business }) {
  const [failed, setFailed] = useState(false);
  return (
    <span className="home-business-avatar" aria-hidden="true">
      {business?.hasPhoto && !failed ? (
        <img
          src={`/api/v1/operations/customer/businesses/${id(business.id)}/photo`}
          alt=""
          loading="lazy"
          onError={() => setFailed(true)}
        />
      ) : (
        <Store size={24} />
      )}
    </span>
  );
}
interface RecentBookingPage {
  from: string;
  through: string;
  hasMore: boolean;
  items: {
    id: string;
    businessId: string;
    businessName: string;
    serviceName: string;
    date: string;
    start: string;
    end: string;
    status: string;
  }[];
}
function RecentBookings() {
  const [page, setPage] = useState(1);
  const recent = useApi<RecentBookingPage>(
    "customer",
    "/customer/bookings/recent?page=" + page,
  );
  return (
    <section
      className="card recent-bookings-parity"
      aria-labelledby="recent-booking-title"
    >
      <div className="row spread recent-heading">
        <div className="recent-icon">
          <CalendarDays size={21} />
        </div>
        <div>
          <h2 id="recent-booking-title">نوبت‌های هفت روز اخیر</h2>
          <small>سوابق نوبت‌های شما</small>
        </div>
        <Link to="/customer/appointments">
          همه نوبت‌ها <ChevronLeft size={15} />
        </Link>
      </div>
      <QueryState query={recent}>
        {(data) => (
          <>
            <p className="recent-range">
              {jalali(data.from)} تا {jalali(data.through)}
            </p>
            {data.items.length ? (
              <div className="recent-list">
                {data.items.map((item) => (
                  <Link
                    className="recent-item"
                    key={item.id}
                    to={`/customer/appointments?businessId=${id(item.businessId)}`}
                  >
                    <div>
                      <strong>{item.serviceName}</strong>
                      <p>{item.businessName}</p>
                      <small>
                        <Clock size={13} /> {jalali(item.date)} •{" "}
                        {time(item.start)} تا {time(item.end)}
                      </small>
                    </div>
                    <Badge tone={bookingTone(item.status)}>
                      {statusLabel(item.status)}
                    </Badge>
                  </Link>
                ))}
              </div>
            ) : (
              <Empty>در این بازه نوبتی ثبت نشده است.</Empty>
            )}
            {(page > 1 || data.hasMore) && (
              <div className="row spread recent-pager">
                <Button
                  className="secondary small"
                  disabled={page === 1}
                  onClick={() => setPage((p) => p - 1)}
                >
                  قبلی
                </Button>
                <span>صفحه {fa(page)}</span>
                <Button
                  className="secondary small"
                  disabled={!data.hasMore}
                  onClick={() => setPage((p) => p + 1)}
                >
                  بعدی
                </Button>
              </div>
            )}
          </>
        )}
      </QueryState>
    </section>
  );
}
export function CustomerDetails() {
  const [params] = useSearchParams();
  const business = params.get("business") || params.get("businessId") || "";
  const businesses = useApi<Business[]>("customer", "/customer/businesses"),
    visits = useApi<Visit[]>(
      "customer",
      `/customer/businesses/${id(business)}/visit-history`,
      !!business,
    );
  const b = businesses.data?.find((x) => String(x.id) === business);
  return (
    <>
      <Heading
        title={b?.name || "اطلاعات کسب‌وکار"}
        back="/customer/businesses"
      />
      {b && (
        <section className="card">
          <Avatar kind="business" name={b.name} />
          <h2>{b.name}</h2>
          <p>
            {b.categoryName} • {b.city}
          </p>
          <p className="muted">{b.address}</p>
          <Link
            className="primary"
            to={`/customer/appointments?businessId=${id(b.id)}`}
          >
            درخواست نوبت
          </Link>
        </section>
      )}
      <h2>تاریخچه خدمات</h2>
      <QueryState query={visits}>
        {(rows) =>
          rows.length ? (
            rows.map((v) => (
              <article className="card" key={v.id}>
                <h3>{v.serviceName}</h3>
                <p>
                  تاریخ مراجعه: {jalali(v.visitedOn)}{" "}
                  {v.visitedAtUtc && localTime(v.visitedAtUtc)}
                </p>
                <p className="muted">
                  موعد بعد: {jalali(v.providerDue)}{" "}
                  {v.providerDueAtUtc && localTime(v.providerDueAtUtc)}
                </p>
                {v.customFields?.map((f) => (
                  <Badge key={f.id}>
                    {f.label}: {f.value}
                  </Badge>
                ))}
              </article>
            ))
          ) : (
            <Empty>مراجعه‌ای ثبت نشده است.</Empty>
          )
        }
      </QueryState>
      {b && <RecurringSettings business={business} />}
      {b && <Preferences business={business} />}
    </>
  );
}
interface Preference {
  weekdays: number;
  enabled: boolean;
  leadDays: number | null;
  smsEnabled: boolean;
}
function Preferences({ business }: { business: string }) {
  const base = `/customer/businesses/${id(business)}/preferences`,
    q = useApi<Preference>("customer", base),
    write = useWrite("customer");
  return (
    <section className="card">
      <h2>تنظیمات یادآوری</h2>
      <QueryState query={q}>
        {(p) => (
          <PreferenceForm
            key={JSON.stringify(p)}
            value={p}
            busy={write.isPending}
            onSave={(body) => write.mutate({ path: base, body })}
          />
        )}
      </QueryState>
      {write.isError && <ErrorBox error={write.error} />}
    </section>
  );
}
function PreferenceForm({
  value,
  busy,
  onSave,
}: {
  value: Preference;
  busy: boolean;
  onSave: (p: Preference) => void;
}) {
  const [state, setState] = useState<Preference>({
    ...value,
    leadDays: value.leadDays ?? 3,
  });
  return (
    <form
      className="form-stack"
      onSubmit={(e) => {
        e.preventDefault();
        if (
          state.leadDays !== null &&
          state.leadDays >= 1 &&
          state.leadDays <= 30
        )
          onSave(state);
      }}
    >
      <label className="row">
        <input
          type="checkbox"
          checked={state.enabled}
          onChange={(e) => setState({ ...state, enabled: e.target.checked })}
        />
        یادآوری داخلی
      </label>
      <Field label="روزهای ترجیحی">
        <div className="chips wrap">
          {[
            "شنبه",
            "یکشنبه",
            "دوشنبه",
            "سه‌شنبه",
            "چهارشنبه",
            "پنجشنبه",
            "جمعه",
          ].map((day, i) => (
            <button
              type="button"
              className={
                state.weekdays & (1 << ((i + 6) % 7)) ? "selected" : ""
              }
              key={day}
              onClick={() =>
                setState({
                  ...state,
                  weekdays: state.weekdays ^ (1 << ((i + 6) % 7)),
                })
              }
            >
              {day}
            </button>
          ))}
        </div>
      </Field>
      <Field label="چند روز قبل یادآوری شود؟">
        <input
          type="number"
          min="1"
          max="30"
          required
          value={state.leadDays ?? ""}
          onChange={(e) =>
            setState({
              ...state,
              leadDays: e.target.value ? +e.target.value : null,
            })
          }
        />
      </Field>
      <label className="row">
        <input
          type="checkbox"
          checked={state.smsEnabled}
          onChange={(e) => setState({ ...state, smsEnabled: e.target.checked })}
        />
        رضایت دریافت پیامک یادآوری (در صورت فعال بودن سرویس)
      </label>
      <Button busy={busy} type="submit">
        ذخیره تنظیمات
      </Button>
    </form>
  );
}

function RecurringSettings({ business }: { business: string }) {
  const query = useApi<Recurring[]>(
      "customer",
      `/customer/businesses/${id(business)}/recurring`,
    ),
    write = useWrite("customer");
  return (
    <section className="card form-stack">
      <h2>موعدهای مراجعه دوره‌ای</h2>
      <QueryState query={query}>
        {(rows) =>
          rows.length ? (
            rows.map((r) => (
              <RecurringEditor
                key={r.visitId + ":" + r.effectiveDue}
                value={r}
                busy={write.isPending}
                onSave={(body) =>
                  write.mutate({
                    path: `/customer/businesses/${id(business)}/visits/${id(r.visitId)}/due-date`,
                    body,
                  })
                }
              />
            ))
          ) : (
            <Empty>موعدی ثبت نشده است.</Empty>
          )
        }
      </QueryState>
      {write.isError && <ErrorBox error={write.error} />}{" "}
      {write.isSuccess && (
        <p className="success" role="status">
          موعد مراجعه ذخیره شد.
        </p>
      )}
    </section>
  );
}
function RecurringEditor({
  value,
  busy,
  onSave,
}: {
  value: Recurring;
  busy: boolean;
  onSave: (body: { overrideDate?: string; reset?: boolean }) => void;
}) {
  const [editing, setEditing] = useState(false),
    [date, setDate] = useState(
      value.effectiveDue >= today() ? value.effectiveDue : today(),
    );
  return (
    <article className="card form-stack">
      <h3>{value.serviceName}</h3>
      <span>موعد فعلی: {jalali(value.effectiveDue)}</span>
      <p className="muted">
        موعد پیشنهاد شده توسط کسب‌وکار: {jalali(value.providerDue)}
      </p>
      {value.customerOverride && <Badge>موعد تغییر داده شده</Badge>}
      <button className="secondary" onClick={() => setEditing(!editing)}>
        {editing ? "انصراف" : "تغییر موعد مراجعه"}
      </button>
      {editing && (
        <>
          <PersianDatePicker
            label="موعد جدید"
            value={date}
            onChange={setDate}
          />
          <Button
            busy={busy}
            onClick={() => {
              onSave({ overrideDate: date });
              setEditing(false);
            }}
          >
            ذخیره موعد
          </Button>
        </>
      )}
      {value.customerOverride && (
        <Button
          className="secondary"
          busy={busy}
          onClick={() => onSave({ reset: true })}
        >
          بازگشت به موعد پیشنهادی
        </Button>
      )}
    </article>
  );
}
