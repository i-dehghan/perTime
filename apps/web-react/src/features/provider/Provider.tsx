import { useState, type FormEvent } from "react";
import { Link, useSearchParams } from "react-router-dom";
import { useApi, useWrite } from "../../lib/query";
import { id, type Business, type Category, type Service } from "../../lib/api";
import {
  ScrollNumber,
  numericOptions,
  ProviderSheet,
} from "./ActivityControls";
import { fa, jalali, localTime, today } from "../../lib/locale";
import {
  Avatar,
  Badge,
  Button,
  Empty,
  ErrorBox,
  Field,
  Heading,
  PersianDatePicker,
  QueryState,
  SearchField,
  SelectBusiness,
} from "../shared/ui";
interface Client {
  id: string;
  displayName: string;
  mobile: string;
}
interface Visit {
  id: string;
  serviceName: string;
  customerName?: string;
  visitedOn: string;
  visitedAtUtc?: string | null;
  providerDueAtUtc?: string | null;
  providerDue: string;
}
export function ProviderHome() {
  const [business, setBusiness] = useState(""),
    [search, setSearch] = useState("");
  const base = `/provider/businesses/${id(business)}`,
    rows = useApi<Client[]>("provider", base + "/customers", !!business),
    visits = useApi<Visit[]>("provider", base + "/visits", !!business);
  return (
    <>
      <SelectBusiness role="provider" value={business} onChange={setBusiness} />
      {business && (
        <>
          <QueryState query={visits}>
            {(items) => (
              <section className="due-ring">
                <div>
                  <strong>مراجعات ثبت‌شده</strong>
                  <h2>{fa(items.length)} مراجعه</h2>
                  <Link
                    className="secondary"
                    to={`/provider/visit?businessId=${id(business)}`}
                  >
                    ثبت مراجعه جدید
                  </Link>
                </div>
                <span className="ring-badge">
                  {fa(rows.data?.length ?? 0)} نفر
                </span>
              </section>
            )}
          </QueryState>
          <Link
            className="primary"
            to={`/provider/relationships?businessId=${id(business)}`}
          >
            + دعوت مشتری جدید
          </Link>
          <div className="row spread">
            <h2>لیست مشتریان</h2>
            <span className="muted">{fa(rows.data?.length ?? 0)} نفر</span>
          </div>
          <SearchField value={search} onChange={setSearch} />
          <QueryState query={rows}>
            {(clients) => {
              const show = clients.filter(
                (c) =>
                  c.displayName.includes(search) || c.mobile?.includes(search),
              );
              return show.length ? (
                show.map((c) => (
                  <article className="card visit-card" key={c.id}>
                    <Avatar name={c.displayName} />
                    <div>
                      <h3>{c.displayName}</h3>
                      <p dir="ltr">{fa(c.mobile || "")}</p>
                      <Link
                        to={`/provider/visit?businessId=${id(business)}&customerId=${id(c.id)}`}
                      >
                        ثبت مراجعه
                      </Link>
                    </div>
                  </article>
                ))
              ) : (
                <Empty>مشتری‌ای یافت نشد.</Empty>
              );
            }}
          </QueryState>
        </>
      )}
    </>
  );
}
export { ProviderSetup } from "./profile/ProviderSetup";
export { ProviderCategory } from "./ActivityControls";
const recurrenceLabels = {
  hour: "ساعت",
  day: "روز",
  month: "ماه",
  year: "سال",
};
const recurrenceMax = (unit: keyof typeof recurrenceLabels) =>
  unit === "year" ? 10 : unit === "month" ? 120 : 3650;
export function ProviderServices() {
  const [params] = useSearchParams();
  const [business, setBusiness] = useState(params.get("businessId") || ""),
    [name, setName] = useState(""),
    [interval, setInterval] = useState(30),
    [unit, setUnit] = useState<"hour" | "day" | "month" | "year">("day"),
    [duration, setDuration] = useState(0),
    [editing, setEditing] = useState(""),
    [fieldService, setFieldService] = useState(""),
    [toggleService, setToggleService] = useState<Service | null>(null);
  const base = `/provider/businesses/${id(business)}`,
    catalog = useApi<Service[]>(
      "provider",
      base + "/service-catalog",
      !!business,
    ),
    businesses = useApi<Business[]>("provider", "/provider/businesses"),
    cats = useApi<Category[]>("provider", "/provider/categories"),
    write = useWrite("provider");
  const selectedBusiness = businesses.data?.find(
      (b) => String(b.id) === business,
    ),
    currentCategory = (cats.data ?? []).find(
      (c) => String(c.id) === String(selectedBusiness?.categoryId),
    );
  function submit(e: FormEvent) {
    e.preventDefault();
    write.mutate(
      {
        path: base + "/services" + (editing ? "/" + id(editing) : ""),
        body: {
          name: name.trim(),
          categoryId: selectedBusiness?.categoryId,
          intervalDays: interval,
          recurrenceUnit: unit,
          durationMinutes: duration,
        },
      },
      {
        onSuccess: () => {
          setName("");
          setEditing("");
        },
      },
    );
  }
  return (
    <>
      <Heading
        title="مدیریت خدمات"
        description="خدمات، دوره مراجعه و وضعیت فعال بودن آن‌ها"
        back={
          params.get("from") === "category"
            ? `/provider/category?businessId=${id(business)}`
            : "/provider"
        }
      />
      <SelectBusiness
        role="provider"
        value={business}
        onChange={(v) => {
          setBusiness(v);
          setEditing("");
          setFieldService("");
          setToggleService(null);
          setName("");
        }}
      />
      {business && (
        <>
          <form className="card form-stack" onSubmit={submit}>
            <h2>{editing ? "ویرایش خدمت" : "افزودن خدمت"}</h2>
            <Field label="عنوان خدمت">
              <input
                required
                maxLength={120}
                value={name}
                onChange={(e) => setName(e.target.value)}
              />
            </Field>
            {selectedBusiness && (
              <p className="provider-card-context">
                فعالیت فعلی: <strong>{selectedBusiness.categoryName}</strong>
              </p>
            )}
            <Field label="واحد دوره مراجعه">
              <select
                value={unit}
                onChange={(e) => {
                  const next = e.target.value as typeof unit;
                  setUnit(next);
                  setInterval(Math.min(interval, recurrenceMax(next)));
                }}
              >
                {Object.entries(recurrenceLabels).map(([v, text]) => (
                  <option value={v} key={v}>
                    {text}
                  </option>
                ))}
              </select>
            </Field>
            <ScrollNumber
              label="فاصله مراجعه"
              value={interval}
              options={numericOptions(1, recurrenceMax(unit))}
              onChange={setInterval}
              display={(n) => `${fa(n)} ${recurrenceLabels[unit]}`}
            />
            <ScrollNumber
              label="مدت انجام خدمت (مستقل از دوره مراجعه)"
              value={duration}
              options={[0, ...numericOptions(5, 240)]}
              onChange={setDuration}
              display={(n) =>
                n === 0 ? "مطابق فاصله شروع نوبت کسب‌وکار" : `${fa(n)} دقیقه`
              }
            />
            <Button
              busy={write.isPending}
              type="submit"
              disabled={
                !currentCategory ||
                !name.trim() ||
                interval < 1 ||
                interval > recurrenceMax(unit)
              }
            >
              {editing ? "ذخیره ویرایش" : "افزودن خدمت"}
            </Button>
            {editing && (
              <button
                type="button"
                className="secondary"
                onClick={() => {
                  setEditing("");
                  setName("");
                }}
              >
                انصراف
              </button>
            )}
          </form>
          {write.isError && <ErrorBox error={write.error} />}
          <QueryState query={catalog}>
            {(rows) =>
              rows.length ? (
                rows.map((s) => (
                  <article className="card" key={s.id} data-service-id={s.id}>
                    <div className="row spread">
                      <h3>{s.name}</h3>
                      <Badge tone={s.isActive ? "good" : "neutral"}>
                        {s.isActive ? "فعال" : "غیرفعال"}
                      </Badge>
                    </div>
                    <p className="provider-card-context">
                      {(cats.data ?? []).find(
                        (c) => String(c.id) === String(s.categoryId),
                      )?.name ?? "دسته‌بندی قبلی"}
                      {String(s.categoryId) !==
                        String(selectedBusiness?.categoryId) && (
                        <Badge tone="neutral">سابقه فعالیت قبلی</Badge>
                      )}
                    </p>
                    <p className="muted">
                      دوره: {fa(s.intervalDays ?? 0)}{" "}
                      {recurrenceLabels[s.recurrenceUnit ?? "day"]}
                    </p>
                    <div className="provider-activity-actions">
                      <button
                        className="secondary"
                        disabled={
                          !s.isActive ||
                          String(s.categoryId) !==
                            String(selectedBusiness?.categoryId)
                        }
                        onClick={() => {
                          setEditing(s.id);
                          setName(s.name);
                          setInterval(s.intervalDays ?? 30);
                          setUnit(s.recurrenceUnit ?? "day");
                          setDuration(s.durationMinutes ?? 0);
                          window.scrollTo({ top: 0, behavior: "smooth" });
                        }}
                      >
                        ویرایش
                      </button>
                      <Button
                        className={s.isActive ? "danger" : "secondary"}
                        busy={write.isPending}
                        disabled={
                          !s.isActive &&
                          String(s.categoryId) !==
                            String(selectedBusiness?.categoryId)
                        }
                        onClick={() => {
                          write.reset();
                          setToggleService(s);
                        }}
                      >
                        {s.isActive ? "غیرفعال کردن" : "فعال کردن"}
                      </Button>
                      <button
                        className="secondary"
                        disabled={
                          !s.isActive ||
                          String(s.categoryId) !==
                            String(selectedBusiness?.categoryId)
                        }
                        onClick={() =>
                          setFieldService(fieldService === s.id ? "" : s.id)
                        }
                      >
                        فیلدهای اختصاصی
                      </button>
                    </div>
                    {fieldService === s.id && (
                      <ServiceFields business={business} service={s.id} />
                    )}
                  </article>
                ))
              ) : (
                <Empty>خدمتی تعریف نشده است.</Empty>
              )
            }
          </QueryState>
          {toggleService && (
            <ProviderSheet
              title={
                toggleService.isActive ? "غیرفعال‌سازی خدمت" : "فعال‌سازی خدمت"
              }
              busy={write.isPending}
              onClose={() => setToggleService(null)}
            >
              <p>{toggleService.name}</p>
              <p className="muted">
                {toggleService.isActive
                  ? "خدمت برای رزروهای جدید در دسترس نخواهد بود. نوبت‌ها و سابقه قبلی محفوظ است."
                  : "خدمت دوباره برای رزرو و مراجعه در دسترس خواهد بود."}
              </p>
              {write.isError && <ErrorBox error={write.error} />}
              <div className="provider-sheet-actions">
                <button
                  className="secondary"
                  type="button"
                  onClick={() => setToggleService(null)}
                >
                  انصراف
                </button>
                <Button
                  busy={write.isPending}
                  type="button"
                  className={toggleService.isActive ? "danger" : "primary"}
                  onClick={() =>
                    write.mutate(
                      {
                        path: base + `/services/${id(toggleService.id)}/active`,
                        body: { isActive: !toggleService.isActive },
                      },
                      {
                        onSuccess: () => {
                          setToggleService(null);
                          setEditing("");
                          setFieldService("");
                          setName("");
                        },
                      },
                    )
                  }
                >
                  تأیید {toggleService.isActive ? "غیرفعال‌سازی" : "فعال‌سازی"}
                </Button>
              </div>
            </ProviderSheet>
          )}
        </>
      )}
    </>
  );
}
interface WorkDay {
  enabled: boolean;
  start: string;
  end: string;
  second: boolean;
  start2: string;
  end2: string;
}
interface Schedule {
  days: WorkDay[];
  holidays: string[];
  slotMinutes: number;
}
export function ProviderSchedule() {
  const [business, setBusiness] = useState("");
  const base = `/provider/businesses/${id(business)}/work-schedule`,
    q = useApi<Schedule>("provider", base, !!business),
    write = useWrite("provider");
  return (
    <>
      <Heading
        title="تنظیمات ساعت کاری"
        description="روزها، ساعت شروع و پایان و مدت نوبت را تنظیم کنید."
      />
      <SelectBusiness role="provider" value={business} onChange={setBusiness} />
      {business && (
        <QueryState query={q}>
          {(value) => (
            <ScheduleForm
              key={business + JSON.stringify(value)}
              value={value}
              busy={write.isPending}
              onSave={(body) => write.mutate({ path: base, body })}
            />
          )}
        </QueryState>
      )}
      {write.isError && <ErrorBox error={write.error} />}{" "}
      {write.isSuccess && <p className="success">برنامه کاری ذخیره شد.</p>}
    </>
  );
}
function ClockSelect({
  value,
  onChange,
  label,
}: {
  value: string;
  onChange: (v: string) => void;
  label: string;
}) {
  const normalized = value?.slice(0, 5) || "09:00";
  const [hours, minutes] = normalized.split(":");
  return (
    <Field label={label}>
      <div className="time-select">
        <select
          aria-label={label + " ساعت"}
          value={hours}
          onChange={(e) => onChange(e.target.value + ":" + minutes)}
        >
          {Array.from({ length: 24 }, (_, i) => (
            <option value={String(i).padStart(2, "0")} key={i}>
              {fa(i)} {i < 12 ? "صبح" : i < 16 ? "ظهر" : i < 20 ? "عصر" : "شب"}
            </option>
          ))}
        </select>
        <select
          aria-label={label + " دقیقه"}
          value={minutes}
          onChange={(e) => onChange(hours + ":" + e.target.value)}
        >
          {Array.from({ length: 60 }, (_, i) => (
            <option value={String(i).padStart(2, "0")} key={i}>
              {fa(String(i).padStart(2, "0"))}
            </option>
          ))}
        </select>
      </div>
    </Field>
  );
}
function ScheduleForm({
  value,
  busy,
  onSave,
}: {
  value: Schedule;
  busy: boolean;
  onSave: (s: Schedule) => void;
}) {
  const [state, setState] = useState(value),
    [holiday, setHoliday] = useState(today());
  const names = [
    "شنبه",
    "یکشنبه",
    "دوشنبه",
    "سه‌شنبه",
    "چهارشنبه",
    "پنجشنبه",
    "جمعه",
  ];
  function update(i: number, patch: Partial<WorkDay>) {
    setState((s) => ({
      ...s,
      days: s.days.map((d, k) => (k === i ? { ...d, ...patch } : d)),
    }));
  }
  const valid =
    state.days.some((d) => d.enabled) &&
    state.days.every(
      (d) =>
        !d.enabled ||
        (d.start < d.end &&
          (!d.second || (d.end <= d.start2 && d.start2 < d.end2))),
    ) &&
    state.slotMinutes >= 5 &&
    state.slotMinutes <= 240;
  return (
    <form
      className="form-stack"
      onSubmit={(e) => {
        e.preventDefault();
        if (valid) onSave(state);
      }}
    >
      {state.days.map((d, i) => (
        <section className="card schedule-day" key={i}>
          <label className="row spread">
            <strong>{names[i]}</strong>
            <input
              type="checkbox"
              checked={d.enabled}
              onChange={(e) => update(i, { enabled: e.target.checked })}
            />
          </label>
          {d.enabled && (
            <>
              <div className="grid2">
                <ClockSelect
                  label="شروع"
                  value={d.start}
                  onChange={(start) => update(i, { start })}
                />
                <ClockSelect
                  label="پایان"
                  value={d.end}
                  onChange={(end) => update(i, { end })}
                />
              </div>
              <label className="row">
                <input
                  type="checkbox"
                  checked={d.second}
                  onChange={(e) => update(i, { second: e.target.checked })}
                />
                بازه دوم (بعد از استراحت)
              </label>
              {d.second && (
                <div className="grid2">
                  <ClockSelect
                    label="شروع مجدد"
                    value={d.start2}
                    onChange={(start2) => update(i, { start2 })}
                  />
                  <ClockSelect
                    label="پایان"
                    value={d.end2}
                    onChange={(end2) => update(i, { end2 })}
                  />
                </div>
              )}
            </>
          )}
        </section>
      ))}
      <section className="card form-stack">
        <ScrollNumber
          label="مدت هر نوبت (دقیقه)"
          value={state.slotMinutes}
          options={numericOptions(5, 240)}
          onChange={(slotMinutes) => setState({ ...state, slotMinutes })}
          display={(n) => `${fa(n)} دقیقه`}
        />
        <PersianDatePicker
          label="افزودن تعطیلی"
          value={holiday}
          onChange={setHoliday}
        />
        <Button
          className="secondary"
          type="button"
          onClick={() =>
            setState({
              ...state,
              holidays: [...new Set([...state.holidays, holiday])],
            })
          }
        >
          افزودن روز تعطیل
        </Button>
        {state.holidays.map((h) => (
          <div className="row spread" key={h}>
            <span>{jalali(h)}</span>
            <button
              type="button"
              className="text-btn"
              onClick={() =>
                setState({
                  ...state,
                  holidays: state.holidays.filter((x) => x !== h),
                })
              }
            >
              حذف
            </button>
          </div>
        ))}
      </section>
      {!valid && (
        <p className="muted">
          حداقل یک روز کاری با بازه‌های معتبر و بدون هم‌پوشانی تعریف کنید.
        </p>
      )}
      <Button type="submit" busy={busy} disabled={!valid}>
        ذخیره اطلاعات
      </Button>
    </form>
  );
}
interface CustomField {
  id: string;
  label: string;
  type: string;
  options?: string[];
  required?: boolean;
  isActive?: boolean;
}
export function ProviderVisit() {
  const [params] = useSearchParams();
  const [business, setBusiness] = useState(params.get("businessId") || ""),
    [customer, setCustomer] = useState(params.get("customerId") || ""),
    [service, setService] = useState(""),
    [visited, setVisited] = useState(today()),
    [visitedTime, setVisitedTime] = useState(""),
    [custom, setCustom] = useState<Record<string, string>>({});
  const base = `/provider/businesses/${id(business)}`,
    clients = useApi<Client[]>("provider", base + "/customers", !!business),
    services = useApi<Service[]>(
      "provider",
      base + "/service-catalog",
      !!business,
    ),
    visits = useApi<Visit[]>("provider", base + "/visits", !!business),
    write = useWrite("provider");
  const selected = services.data?.find((s) => s.id === service),
    serviceFields = useApi<CustomField[]>(
      "provider",
      base + `/services/${id(service)}/fields`,
      !!business && !!service,
    ),
    fields = useApi<CustomField[]>(
      "provider",
      `/provider/categories/${id(selected?.categoryId)}/fields`,
      !!selected?.categoryId,
    );
  return (
    <>
      <Heading
        title="ثبت مراجعه جدید"
        description="برای مشتری عضو و یکی از خدمات فعال این کسب‌وکار"
      />
      <SelectBusiness
        role="provider"
        value={business}
        onChange={(v) => {
          setBusiness(v);
          setCustomer("");
          setService("");
        }}
      />
      {business && (
        <>
          <form
            className="card form-stack"
            onSubmit={(e) => {
              e.preventDefault();
              write.mutate(
                {
                  path: base + "/visits",
                  body: {
                    requestId: crypto.randomUUID(),
                    customerId: customer,
                    serviceId: service,
                    visitedOn: visited,
                    visitTime:
                      selected?.recurrenceUnit === "hour"
                        ? visitedTime
                        : undefined,
                    customFields: Object.entries(custom).map(([id, value]) => ({
                      id,
                      value,
                    })),
                  },
                },
                {
                  onSuccess: () => {
                    setService("");
                    setCustom({});
                  },
                },
              );
            }}
          >
            <QueryState query={clients}>
              {(rows) => (
                <Field label="مشتری">
                  <select
                    required
                    value={customer}
                    onChange={(e) => setCustomer(e.target.value)}
                  >
                    <option value="">انتخاب مشتری</option>
                    {rows.map((c) => (
                      <option key={c.id} value={c.id}>
                        {c.displayName}
                      </option>
                    ))}
                  </select>
                </Field>
              )}
            </QueryState>
            <QueryState query={services}>
              {(rows) => (
                <Field label="خدمت">
                  <select
                    required
                    value={service}
                    onChange={(e) => {
                      setService(e.target.value);
                      setVisitedTime("");
                      setCustom({});
                    }}
                  >
                    <option value="">انتخاب خدمت</option>
                    {rows
                      .filter((s) => s.isActive !== false)
                      .map((s) => (
                        <option key={s.id} value={s.id}>
                          {s.name}
                        </option>
                      ))}
                  </select>
                </Field>
              )}
            </QueryState>
            <PersianDatePicker
              label="تاریخ مراجعه"
              min="2020-01-01"
              value={visited}
              onChange={setVisited}
              max={today()}
            />
            {selected?.recurrenceUnit === "hour" && (
              <Field label="ساعت دقیق مراجعه">
                <input
                  type="time"
                  value={visitedTime}
                  required
                  onChange={(e) => setVisitedTime(e.target.value)}
                />
              </Field>
            )}
            {selected?.categoryId && (
              <QueryState query={fields}>
                {(rows) =>
                  rows.map((f) => (
                    <Field key={f.id} label={f.label}>
                      {f.type === "select" ? (
                        <select
                          required={f.required}
                          value={custom[f.id] || ""}
                          onChange={(e) =>
                            setCustom({ ...custom, [f.id]: e.target.value })
                          }
                        >
                          <option value="">انتخاب</option>
                          {f.options?.map((opt) => (
                            <option key={opt}>{opt}</option>
                          ))}
                        </select>
                      ) : (
                        <input
                          required={f.required}
                          type={f.type === "number" ? "number" : "text"}
                          value={custom[f.id] || ""}
                          onChange={(e) =>
                            setCustom({ ...custom, [f.id]: e.target.value })
                          }
                        />
                      )}
                    </Field>
                  ))
                }
              </QueryState>
            )}
            {service && (
              <QueryState query={serviceFields}>
                {(rows) =>
                  rows
                    .filter((f) => f.isActive !== false)
                    .map((f) => (
                      <Field key={f.id} label={f.label}>
                        {f.type === "select" ? (
                          <select
                            value={custom[f.id] || ""}
                            onChange={(e) =>
                              setCustom({ ...custom, [f.id]: e.target.value })
                            }
                          >
                            <option value="">انتخاب</option>
                            {f.options?.map((opt) => (
                              <option key={opt}>{opt}</option>
                            ))}
                          </select>
                        ) : (
                          <input
                            type={f.type === "number" ? "number" : "text"}
                            value={custom[f.id] || ""}
                            onChange={(e) =>
                              setCustom({ ...custom, [f.id]: e.target.value })
                            }
                          />
                        )}
                      </Field>
                    ))
                }
              </QueryState>
            )}
            <Button
              type="submit"
              busy={write.isPending}
              disabled={
                !customer ||
                !service ||
                (selected?.recurrenceUnit === "hour" && !visitedTime)
              }
            >
              ثبت مراجعه
            </Button>
          </form>
          {write.isError && <ErrorBox error={write.error} />}{" "}
          {write.isSuccess && <p className="success">مراجعه ذخیره شد.</p>}
          <h2>تاریخچه مراجعات</h2>
          <QueryState query={visits}>
            {(rows) =>
              rows.length ? (
                rows.map((v) => (
                  <article className="card" key={v.id}>
                    <h3>{v.serviceName}</h3>
                    <p>{v.customerName}</p>
                    <p className="muted">
                      {jalali(v.visitedOn)}{" "}
                      {v.visitedAtUtc ? localTime(v.visitedAtUtc) : ""}
                    </p>
                    {v.providerDueAtUtc && (
                      <p>
                        موعد: {jalali(v.providerDueAtUtc)}{" "}
                        {localTime(v.providerDueAtUtc)}
                      </p>
                    )}
                  </article>
                ))
              ) : (
                <Empty>مراجعه‌ای ثبت نشده است.</Empty>
              )
            }
          </QueryState>
        </>
      )}
    </>
  );
}

function ServiceFields({
  business,
  service,
}: {
  business: string;
  service: string;
}) {
  const base = `/provider/businesses/${id(business)}/services/${id(service)}/fields`,
    q = useApi<CustomField[]>("provider", base),
    write = useWrite("provider"),
    [label, setLabel] = useState(""),
    [type, setType] = useState("text"),
    [opts, setOpts] = useState(""),
    [editing, setEditing] = useState("");
  return (
    <section className="form-stack">
      <hr />
      <h3>فیلدهای این خدمت</h3>
      <QueryState query={q}>
        {(rows) =>
          rows.map((f) => (
            <div className="row spread" key={f.id}>
              <span>{f.label}</span>
              <button
                className="secondary small"
                onClick={() => {
                  setEditing(f.id);
                  setLabel(f.label);
                  setType(f.type);
                  setOpts(f.options?.join("،") || "");
                }}
              >
                ویرایش
              </button>
              <Button
                className="secondary small"
                busy={write.isPending}
                onClick={() =>
                  write.mutate({
                    path: base + `/${id(f.id)}`,
                    body: {
                      label: f.label,
                      type: f.type,
                      required: false,
                      options: f.options ?? [],
                      isActive: !f.isActive,
                    },
                  })
                }
              >
                {f.isActive ? "غیرفعال" : "فعال"}
              </Button>
            </div>
          ))
        }
      </QueryState>
      <Field label="عنوان فیلد">
        <input value={label} onChange={(e) => setLabel(e.target.value)} />
      </Field>
      <Field label="نوع">
        <select value={type} onChange={(e) => setType(e.target.value)}>
          <option value="text">متن</option>
          <option value="number">عدد</option>
          <option value="select">انتخابی</option>
        </select>
      </Field>
      {type === "select" && (
        <Field label="گزینه‌ها با ویرگول">
          <input value={opts} onChange={(e) => setOpts(e.target.value)} />
        </Field>
      )}
      <Button
        busy={write.isPending}
        disabled={!label.trim() || (type === "select" && !opts.trim())}
        onClick={() =>
          write.mutate(
            {
              path: base + (editing ? "/" + id(editing) : ""),
              body: {
                label: label.trim(),
                type,
                options:
                  type === "select"
                    ? opts
                        .split(/[,،]/)
                        .map((s) => s.trim())
                        .filter(Boolean)
                    : [],
              },
            },
            {
              onSuccess: () => {
                setLabel("");
                setEditing("");
                setOpts("");
              },
            },
          )
        }
      >
        ذخیره فیلد
      </Button>
      {write.isError && <ErrorBox error={write.error} />}
    </section>
  );
}
