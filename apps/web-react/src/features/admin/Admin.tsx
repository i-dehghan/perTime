import { useState, type FormEvent, type ReactNode } from "react";
import { Users, Store, Calendar, ClipboardList } from "lucide-react";
import { useApi, useWrite } from "../../lib/query";
import { id, type Category, type Business, type Role } from "../../lib/api";
import { fa, jalali, statusLabel, validMobile, mobile } from "../../lib/locale";
import {
  Badge,
  Button,
  Empty,
  ErrorBox,
  Field,
  Heading,
  QueryState,
  SearchField,
} from "../shared/ui";
interface Row {
  id: string;
  name: string;
  detail: string;
  status: string;
  date?: string;
}
interface Summary {
  customers: number;
  businesses: number;
  visits: number;
  bookings: number;
  series: { date: string; visits: number; bookings: number }[];
  statuses: { label: string; total: number }[];
  cities: { label: string; total: number }[];
  recent: Row[];
}
function Table({
  headers,
  children,
}: {
  headers: string[];
  children: ReactNode;
}) {
  return (
    <div className="table-wrap">
      <table>
        <thead>
          <tr>
            {headers.map((h) => (
              <th key={h}>{h}</th>
            ))}
          </tr>
        </thead>
        <tbody>{children}</tbody>
      </table>
    </div>
  );
}
export function AdminDashboard() {
  const q = useApi<Summary>("admin", "/admin/summary");
  return (
    <>
      <Heading
        title="داشبورد مدیریت"
        description="نمای کلی از فعالیت‌های پرتایم"
      />
      <QueryState query={q}>
        {(s) => (
          <>
            <div className="metrics">
              {(
                [
                  [Users, "مشتریان", s.customers],
                  [Store, "کسب‌وکارها", s.businesses],
                  [ClipboardList, "مراجعات", s.visits],
                  [Calendar, "نوبت‌ها", s.bookings],
                ] as const
              ).map(([Icon, label, value]) => (
                <article className="metric" key={label}>
                  <Icon size={25} />
                  <span>{label}</span>
                  <strong>{fa(value ?? 0)}</strong>
                </article>
              ))}
            </div>
            <div className="admin-grid">
              <section className="card">
                <h2>روند مراجعات و نوبت‌ها</h2>
                {s.series?.length ? (
                  <div className="chart">
                    {s.series.map((x) => (
                      <div key={x.date} className="chart-column">
                        <div className="bars">
                          <span
                            style={{
                              height:
                                Math.max(
                                  3,
                                  (x.visits /
                                    Math.max(
                                      1,
                                      ...s.series.map((y) =>
                                        Math.max(y.visits, y.bookings),
                                      ),
                                    )) *
                                    100,
                                ) + "%",
                            }}
                            title={`${fa(x.visits)} مراجعه`}
                          />
                          <span
                            style={{
                              height:
                                Math.max(
                                  3,
                                  (x.bookings /
                                    Math.max(
                                      1,
                                      ...s.series.map((y) =>
                                        Math.max(y.visits, y.bookings),
                                      ),
                                    )) *
                                    100,
                                ) + "%",
                            }}
                            title={`${fa(x.bookings)} نوبت`}
                          />
                        </div>
                        <small>{jalali(x.date)}</small>
                      </div>
                    ))}
                  </div>
                ) : (
                  <Empty />
                )}
                <p className="muted">
                  ● مراجعات　<span className="teal">● نوبت‌ها</span>
                </p>
              </section>
              <section className="card">
                <h2>وضعیت نوبت‌ها</h2>
                {s.statuses?.length ? (
                  s.statuses.map((x) => (
                    <p className="row spread" key={x.label}>
                      <span>{statusLabel(x.label)}</span>
                      <Badge>{fa(x.total)}</Badge>
                    </p>
                  ))
                ) : (
                  <Empty />
                )}
              </section>
            </div>
            <section className="card">
              <h2>فعالیت‌های اخیر</h2>
              <Table headers={["عنوان", "جزئیات", "وضعیت"]}>
                {s.recent?.map((r) => (
                  <tr key={r.id}>
                    <td>{r.name}</td>
                    <td>{r.detail}</td>
                    <td>{statusLabel(r.status)}</td>
                  </tr>
                ))}
              </Table>
            </section>
          </>
        )}
      </QueryState>
    </>
  );
}
export function AdminCategories() {
  const q = useApi<Category[]>("admin", "/admin/categories"),
    write = useWrite("admin"),
    [name, setName] = useState(""),
    [parent, setParent] = useState(""),
    [days, setDays] = useState(""),
    [editing, setEditing] = useState(""),
    [search, setSearch] = useState("");
  function save(e: FormEvent) {
    e.preventDefault();
    write.mutate(
      {
        path: "/admin/categories" + (editing ? "/" + id(editing) : ""),
        body: {
          name: name.trim(),
          parentId: parent || null,
          defaultIntervalDays: days ? +days : null,
        },
      },
      {
        onSuccess: () => {
          setEditing("");
          setName("");
          setParent("");
          setDays("");
        },
      },
    );
  }
  return (
    <>
      <Heading title="دسته‌بندی‌ها" />
      <section className="card">
        <h2>{editing ? "ویرایش دسته‌بندی" : "افزودن دسته‌بندی"}</h2>
        <form className="admin-form" onSubmit={save}>
          <Field label="عنوان">
            <input
              required
              maxLength={120}
              value={name}
              onChange={(e) => setName(e.target.value)}
            />
          </Field>
          <Field label="دسته‌بندی والد">
            <select value={parent} onChange={(e) => setParent(e.target.value)}>
              <option value="">بدون والد</option>
              {q.data
                ?.filter((c) => c.id !== editing)
                .map((c) => (
                  <option key={c.id} value={c.id}>
                    {c.name}
                  </option>
                ))}
            </select>
          </Field>
          <Field label="دوره پیش‌فرض (روز)">
            <input
              type="number"
              min={1}
              max={3650}
              value={days}
              onChange={(e) => setDays(e.target.value)}
            />
          </Field>
          <Button busy={write.isPending} type="submit">
            ذخیره
          </Button>
        </form>
        {write.isError && <ErrorBox error={write.error} />}
      </section>
      <SearchField value={search} onChange={setSearch} />
      <QueryState query={q}>
        {(rows) => (
          <Table headers={["عنوان", "والد", "دوره پیش‌فرض", "عملیات"]}>
            {rows
              .filter((c) => c.name.includes(search))
              .map((c) => (
                <tr key={c.id}>
                  <td>{c.name}</td>
                  <td>{rows.find((p) => p.id === c.parentId)?.name || "—"}</td>
                  <td>
                    {c.defaultIntervalDays ? fa(c.defaultIntervalDays) : "—"}
                  </td>
                  <td>
                    <button
                      className="secondary small"
                      onClick={() => {
                        setEditing(c.id);
                        setName(c.name);
                        setParent(c.parentId || "");
                        setDays(String(c.defaultIntervalDays ?? ""));
                      }}
                    >
                      ویرایش
                    </button>
                  </td>
                </tr>
              ))}
          </Table>
        )}
      </QueryState>
    </>
  );
}
export function AdminBusinesses() {
  const q = useApi<Business[]>("admin", "/admin/businesses"),
    cats = useApi<Category[]>("admin", "/admin/categories"),
    write = useWrite("admin"),
    [search, setSearch] = useState(""),
    [editing, setEditing] = useState(""),
    [draft, setDraft] = useState({
      name: "",
      categoryId: "",
      ownerMobile: "",
      province: "",
      city: "",
      address: "",
    });
  const field = (key: keyof typeof draft, label: string) => (
    <Field key={key} label={label}>
      <input
        required
        value={draft[key]}
        onChange={(e) => setDraft({ ...draft, [key]: e.target.value })}
      />
    </Field>
  );
  return (
    <>
      <Heading title="کسب‌وکارها" />
      <section className="card">
        <h2>{editing ? "ویرایش کسب‌وکار" : "ثبت کسب‌وکار جدید"}</h2>
        <form
          className="admin-form"
          onSubmit={(e) => {
            e.preventDefault();
            write.mutate(
              {
                path: "/admin/businesses" + (editing ? "/" + id(editing) : ""),
                body: {
                  ...draft,
                  ownerMobile: editing ? null : mobile(draft.ownerMobile),
                },
              },
              {
                onSuccess: () => {
                  setEditing("");
                  setDraft({
                    name: "",
                    categoryId: "",
                    ownerMobile: "",
                    province: "",
                    city: "",
                    address: "",
                  });
                },
              },
            );
          }}
        >
          {field("name", "نام کسب‌وکار")}
          <Field label="دسته‌بندی">
            <select
              required
              value={draft.categoryId}
              onChange={(e) =>
                setDraft({ ...draft, categoryId: e.target.value })
              }
            >
              <option value="">انتخاب</option>
              {cats.data?.map((c) => (
                <option key={c.id} value={c.id}>
                  {c.name}
                </option>
              ))}
            </select>
          </Field>
          {!editing && field("ownerMobile", "شماره مالک")}
          {field("province", "استان")}
          {field("city", "شهر")}
          {field("address", "آدرس")}
          <Button
            type="submit"
            busy={write.isPending}
            disabled={!editing && !validMobile(draft.ownerMobile)}
          >
            ذخیره
          </Button>
        </form>
        {write.isError && <ErrorBox error={write.error} />}
      </section>
      <SearchField value={search} onChange={setSearch} />
      <QueryState query={q}>
        {(rows) => (
          <Table
            headers={["نام", "مالک", "دسته‌بندی", "شهر", "وضعیت", "عملیات"]}
          >
            {rows
              .filter((b) =>
                [b.name, b.ownerName, b.city].join(" ").includes(search),
              )
              .map((b) => (
                <tr key={b.id}>
                  <td>{b.name}</td>
                  <td>{b.ownerName || b.ownerHint || "—"}</td>
                  <td>{b.categoryName || "—"}</td>
                  <td>{b.city}</td>
                  <td>
                    <Badge>{statusLabel(b.status || "registered")}</Badge>
                  </td>
                  <td>
                    <button
                      className="secondary small"
                      onClick={() => {
                        setEditing(b.id);
                        setDraft({
                          name: b.name,
                          categoryId: b.categoryId || "",
                          ownerMobile: "",
                          province: b.province || "",
                          city: b.city || "",
                          address: b.address || "",
                        });
                      }}
                    >
                      ویرایش
                    </button>
                  </td>
                </tr>
              ))}
          </Table>
        )}
      </QueryState>
    </>
  );
}
interface FieldRow {
  id: string;
  categoryId: string;
  label: string;
  type: string;
  required: boolean;
  options: string[];
}
export function AdminFields() {
  const q = useApi<FieldRow[]>("admin", "/admin/fields"),
    cats = useApi<Category[]>("admin", "/admin/categories"),
    write = useWrite("admin"),
    [editing, setEditing] = useState(""),
    [draft, setDraft] = useState({
      label: "",
      categoryId: "",
      type: "text",
      required: false,
      options: "",
    });
  return (
    <>
      <Heading
        title="فیلدهای اختصاصی"
        description="تعریف اطلاعاتی مانند مدل خودرو و کارکرد برای دسته‌بندی‌ها"
      />
      <section className="card">
        <form
          className="admin-form"
          onSubmit={(e) => {
            e.preventDefault();
            write.mutate(
              {
                path: "/admin/fields" + (editing ? "/" + id(editing) : ""),
                body: {
                  ...draft,
                  options:
                    draft.type === "select"
                      ? draft.options
                          .split(/[,،]/)
                          .map((s) => s.trim())
                          .filter(Boolean)
                      : [],
                },
              },
              {
                onSuccess: () => {
                  setEditing("");
                  setDraft({
                    label: "",
                    categoryId: "",
                    type: "text",
                    required: false,
                    options: "",
                  });
                },
              },
            );
          }}
        >
          <Field label="عنوان فیلد">
            <input
              required
              value={draft.label}
              onChange={(e) => setDraft({ ...draft, label: e.target.value })}
            />
          </Field>
          <Field label="دسته‌بندی">
            <select
              required
              value={draft.categoryId}
              onChange={(e) =>
                setDraft({ ...draft, categoryId: e.target.value })
              }
            >
              <option value="">انتخاب</option>
              {cats.data?.map((c) => (
                <option key={c.id} value={c.id}>
                  {c.name}
                </option>
              ))}
            </select>
          </Field>
          <Field label="نوع">
            <select
              value={draft.type}
              onChange={(e) => setDraft({ ...draft, type: e.target.value })}
            >
              <option value="text">متن</option>
              <option value="number">عدد</option>
              <option value="select">انتخابی</option>
            </select>
          </Field>
          {draft.type === "select" && (
            <Field label="گزینه‌ها (جدا با ویرگول)">
              <input
                required
                value={draft.options}
                onChange={(e) =>
                  setDraft({ ...draft, options: e.target.value })
                }
              />
            </Field>
          )}
          <label className="row">
            <input
              type="checkbox"
              checked={draft.required}
              onChange={(e) =>
                setDraft({ ...draft, required: e.target.checked })
              }
            />
            الزامی
          </label>
          <Button busy={write.isPending} type="submit">
            ذخیره
          </Button>
        </form>
        {write.isError && <ErrorBox error={write.error} />}
      </section>
      <QueryState query={q}>
        {(rows) => (
          <Table headers={["عنوان", "دسته‌بندی", "نوع", "الزامی", "عملیات"]}>
            {rows.map((f) => (
              <tr key={f.id}>
                <td>{f.label}</td>
                <td>
                  {cats.data?.find((c) => c.id === f.categoryId)?.name || "—"}
                </td>
                <td>
                  {{ text: "متن", number: "عدد", select: "انتخابی" }[f.type] ||
                    f.type}
                </td>
                <td>{f.required ? "بله" : "خیر"}</td>
                <td>
                  <button
                    className="secondary small"
                    onClick={() => {
                      setEditing(f.id);
                      setDraft({ ...f, options: f.options?.join("،") || "" });
                    }}
                  >
                    ویرایش
                  </button>
                </td>
              </tr>
            ))}
          </Table>
        )}
      </QueryState>
    </>
  );
}
export function AdminRecords({
  screen,
  title,
}: {
  screen: string;
  title: string;
}) {
  const q = useApi<Row[]>("admin", "/admin/records/" + screen),
    [search, setSearch] = useState("");
  return (
    <>
      <Heading title={title} />
      <SearchField value={search} onChange={setSearch} />
      <QueryState query={q}>
        {(rows) =>
          rows.length ? (
            <Table headers={["عنوان", "جزئیات", "وضعیت", "تاریخ"]}>
              {rows
                .filter((r) => `${r.name} ${r.detail}`.includes(search))
                .map((r) => (
                  <tr key={r.id}>
                    <td>{r.name}</td>
                    <td>{r.detail}</td>
                    <td>
                      <Badge>{statusLabel(r.status)}</Badge>
                    </td>
                    <td>{r.date ? jalali(r.date) : "—"}</td>
                  </tr>
                ))}
            </Table>
          ) : (
            <Empty />
          )
        }
      </QueryState>
    </>
  );
}
export function AdminSettings() {
  const q = useApi<{ days: number | null }>("admin", "/admin/reminder-default"),
    write = useWrite("admin"),
    [days, setDays] = useState("");
  return (
    <>
      <Heading title="تنظیمات یادآوری" />
      <QueryState query={q}>
        {(current) => (
          <form
            className="card form-stack"
            onSubmit={(e) => {
              e.preventDefault();
              write.mutate({
                path: "/admin/reminder-default",
                body: { days: +(days || current.days || 3) },
              });
            }}
          >
            <Field label="روز پیش‌فرض یادآوری">
              <input
                type="number"
                min={1}
                max={30}
                value={days || current.days || ""}
                onChange={(e) => setDays(e.target.value)}
              />
            </Field>
            <Button busy={write.isPending} type="submit">
              ذخیره
            </Button>
            {write.isError && <ErrorBox error={write.error} />}
          </form>
        )}
      </QueryState>
    </>
  );
}
