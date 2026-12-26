import { useState, type FormEvent } from "react";
import { Link, useSearchParams } from "react-router-dom";
import { useQueryClient } from "@tanstack/react-query";
import { useApi, useWrite } from "../../lib/query";
import {
  operations,
  uploadBusinessPhoto,
  id,
  type Business,
  type Category,
  type Service,
} from "../../lib/api";
import { fa, jalali, today } from "../../lib/locale";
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
export function ProviderSetup() {
  const [business, setBusiness] = useState(""),
    [category, setCategory] = useState(""),
    [name, setName] = useState(""),
    [city, setCity] = useState(""),
    [province, setProvince] = useState(""),
    [address, setAddress] = useState(""),
    [created, setCreated] = useState(""),
    [busy, setBusy] = useState(false),
    [error, setError] = useState<unknown>(null);
  const rows = useApi<Business[]>("provider", "/provider/businesses"),
    categories = useApi<Category[]>("provider", "/provider/categories");
  function select(v: string) {
    setBusiness(v);
    const b = rows.data?.find((x) => String(x.id) === v);
    setName(b?.name || "");
    setCategory(b?.categoryId || "");
    setCity(b?.city || "");
    setProvince(b?.province || "");
    setAddress(b?.address || "");
  }
  async function save(e: FormEvent) {
    e.preventDefault();
    setBusy(true);
    setError(null);
    try {
      const result = await operations.post<{ id: string }>(
        "provider",
        "/provider/businesses/profile",
        {
          id: business || null,
          name,
          categoryId: category,
          province,
          city,
          address,
          requestId: crypto.randomUUID(),
        },
      );
      setCreated(result.id);
      setBusiness(result.id);
      void rows.refetch();
    } catch (e) {
      setError(e);
    } finally {
      setBusy(false);
    }
  }
  return (
    <>
      <Heading
        title="ثبت و اطلاعات کسب‌وکار"
        description="کسب‌وکار به حساب فعلی شما تعلق دارد. مشخصات و محل کسب‌وکار را وارد کنید."
      />
      <QueryState query={rows}>
        {(items) => (
          <Field label="انتخاب کسب‌وکار">
            <select value={business} onChange={(e) => select(e.target.value)}>
              <option value="">ثبت کسب‌وکار جدید</option>
              {items.map((b) => (
                <option key={b.id} value={b.id}>
                  {b.name}
                </option>
              ))}
            </select>
          </Field>
        )}
      </QueryState>
      <form className="card form-stack" onSubmit={save}>
        {(
          [
            ["نام کسب‌وکار", name, setName],
            ["استان", province, setProvince],
            ["شهر", city, setCity],
            ["آدرس", address, setAddress],
          ] as const
        ).map(([label, v, set]) => (
          <Field key={label} label={label}>
            <input
              value={v}
              maxLength={200}
              required
              onChange={(e) => set(e.target.value)}
            />
          </Field>
        ))}
        <QueryState query={categories}>
          {(items) => (
            <Field label="دسته‌بندی کسب‌وکار">
              <select
                required
                value={category}
                onChange={(e) => setCategory(e.target.value)}
              >
                <option value="">انتخاب دسته‌بندی</option>
                {items.map((c) => (
                  <option key={c.id} value={c.id}>
                    {c.name}
                  </option>
                ))}
              </select>
            </Field>
          )}
        </QueryState>
        <Button type="submit" busy={busy} disabled={!category}>
          ذخیره اطلاعات
        </Button>
      </form>
      {error !== null && <ErrorBox error={error} />}{" "}
      {business && (
        <BusinessPhoto
          key={business}
          business={business}
          hasPhoto={
            !!rows.data?.find((b) => String(b.id) === business)?.hasPhoto
          }
        />
      )}
      {created && (
        <div className="card">
          <p className="success">اطلاعات کسب‌وکار ذخیره شد.</p>
          <Link
            className="primary"
            to={`/provider/category?businessId=${id(created)}`}
          >
            انتخاب دسته‌بندی و خدمات
          </Link>
        </div>
      )}
    </>
  );
}
export function ProviderCategory() {
  const [params] = useSearchParams();
  const [business, setBusiness] = useState(params.get("businessId") || ""),
    [cat, setCat] = useState("");
  const categories = useApi<Category[]>("provider", "/provider/categories"),
    write = useWrite("provider");
  return (
    <>
      <Heading
        title="تنظیمات دسته‌بندی"
        description="دسته‌بندی متناسب با فعالیت خود را انتخاب کنید."
      />
      <SelectBusiness role="provider" value={business} onChange={setBusiness} />
      <QueryState query={categories}>
        {(rows) => (
          <div className="choice-list">
            {rows.map((c) => (
              <button
                key={c.id}
                aria-pressed={cat === String(c.id)}
                className={cat === String(c.id) ? "choice selected" : "choice"}
                onClick={() => setCat(String(c.id))}
              >
                {c.name}
              </button>
            ))}
          </div>
        )}
      </QueryState>
      {write.isError && <ErrorBox error={write.error} />}
      <Button
        busy={write.isPending}
        disabled={!business || !cat}
        onClick={() =>
          write.mutate({
            path: `/provider/businesses/${id(business)}/category`,
            body: { categoryId: cat },
          })
        }
      >
        ذخیره دسته‌بندی
      </Button>
      {write.isSuccess && (
        <Link
          className="secondary"
          to={`/provider/services?businessId=${id(business)}`}
        >
          ادامه به تنظیم خدمات
        </Link>
      )}
    </>
  );
}
export function ProviderServices() {
  const [params] = useSearchParams();
  const [business, setBusiness] = useState(params.get("businessId") || ""),
    [name, setName] = useState(""),
    [category, setCategory] = useState(""),
    [interval, setInterval] = useState(30),
    [editing, setEditing] = useState(""),
    [fieldService, setFieldService] = useState("");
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
    allowed = (cats.data ?? []).filter(
      (c) => String(c.id) === String(selectedBusiness?.categoryId),
    );
  function submit(e: FormEvent) {
    e.preventDefault();
    write.mutate(
      {
        path: base + "/services" + (editing ? "/" + id(editing) : ""),
        body: {
          name: name.trim(),
          categoryId: category || selectedBusiness?.categoryId,
          intervalDays: interval,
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
      />
      <SelectBusiness
        role="provider"
        value={business}
        onChange={(v) => {
          setBusiness(v);
          setEditing("");
          setCategory("");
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
            {!editing && allowed.length > 1 && (
              <Field label="دسته‌بندی خدمت">
                <select
                  value={category}
                  onChange={(e) => setCategory(e.target.value)}
                >
                  <option value="">دسته‌بندی اصلی</option>
                  {allowed.map((c) => (
                    <option key={c.id} value={c.id}>
                      {c.name}
                    </option>
                  ))}
                </select>
              </Field>
            )}
            <Field label="فاصله مراجعه (روز)">
              <input
                type="number"
                min={1}
                max={3650}
                required
                value={interval}
                onChange={(e) => setInterval(+e.target.value)}
              />
            </Field>
            <Button
              busy={write.isPending}
              type="submit"
              disabled={!name.trim() || interval < 1 || interval > 3650}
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
                  <article className="card" key={s.id}>
                    <div className="row spread">
                      <h3>{s.name}</h3>
                      <Badge tone={s.isActive ? "good" : "neutral"}>
                        {s.isActive ? "فعال" : "غیرفعال"}
                      </Badge>
                    </div>
                    <p className="muted">دوره: {fa(s.intervalDays ?? 0)} روز</p>
                    <div className="row">
                      <button
                        className="secondary"
                        onClick={() => {
                          setEditing(s.id);
                          setName(s.name);
                          setInterval(s.intervalDays ?? 30);
                          window.scrollTo({ top: 0, behavior: "smooth" });
                        }}
                      >
                        ویرایش
                      </button>
                      <Button
                        className="secondary"
                        busy={write.isPending}
                        onClick={() =>
                          write.mutate({
                            path: base + `/services/${id(s.id)}/active`,
                            body: { isActive: !s.isActive },
                          })
                        }
                      >
                        {s.isActive ? "غیرفعال کردن" : "فعال کردن"}
                      </Button>
                      <button
                        className="secondary"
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
        <Field label="مدت هر نوبت (دقیقه)">
          <input
            type="number"
            min="5"
            max="240"
            required
            value={state.slotMinutes}
            onChange={(e) =>
              setState({ ...state, slotMinutes: +e.target.value })
            }
          />
        </Field>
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
            />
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
              disabled={!customer || !service}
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
                    <p className="muted">{jalali(v.visitedOn)}</p>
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

function BusinessPhoto({
  business,
  hasPhoto,
}: {
  business: string;
  hasPhoto: boolean;
}) {
  const qc = useQueryClient();
  const [file, setFile] = useState<File | null>(null),
    [busy, setBusy] = useState(false),
    [version, setVersion] = useState(0),
    [error, setError] = useState<unknown>(null),
    [saved, setSaved] = useState(false);
  const submit = async () => {
    if (!file || busy) return;
    setBusy(true);
    setError(null);
    setSaved(false);
    try {
      await uploadBusinessPhoto(business, file);
      setVersion(Date.now());
      setFile(null);
      setSaved(true);
      await qc.invalidateQueries({
        queryKey: ["provider", "/provider/businesses"],
      });
    } catch (e) {
      setError(e);
    } finally {
      setBusy(false);
    }
  };
  return (
    <section className="card form-stack">
      <h2>عکس کسب‌وکار</h2>
      {(hasPhoto || saved) && (
        <img
          className="business-photo-preview"
          src={`/api/v1/operations/provider/businesses/${id(business)}/photo?v=${version}`}
          alt="عکس کسب‌وکار"
        />
      )}
      <Field label="انتخاب عکس">
        <input
          type="file"
          accept="image/jpeg,image/png,image/webp"
          onChange={(e) => {
            setFile(e.target.files?.[0] ?? null);
            setError(null);
          }}
        />
      </Field>
      <p className="muted">
        تصویر JPEG، PNG یا WebP تا ۲ مگابایت و ابعاد حداکثر ۲۰۴۸ در ۲۰۴۸ پیکسل
      </p>
      <Button busy={busy} disabled={!file} onClick={() => void submit()}>
        ذخیره عکس
      </Button>
      {saved && (
        <p className="success" role="status">
          عکس کسب‌وکار ذخیره شد.
        </p>
      )}
      {error !== null && <ErrorBox error={error} />}
    </section>
  );
}
