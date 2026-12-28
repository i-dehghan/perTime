import { useState, useEffect, type FormEvent } from "react";
import { useSearchParams } from "react-router-dom";
import { useApi, useWrite } from "../../lib/query";
import {
  id,
  type Booking as BookingRow,
  type Service,
  type Slot,
} from "../../lib/api";
import { AppointmentReminder } from "./AppointmentReminder";
import { useSession } from "../auth/Session";
import {
  Badge,
  Button,
  Empty,
  ErrorBox,
  Field,
  Heading,
  PersianDatePicker,
  QueryState,
  SelectBusiness,
} from "./ui";
import {
  dayPart,
  fa,
  jalali,
  statusLabel,
  time,
  today,
} from "../../lib/locale";
export interface Options {
  services: Service[];
  workIntervals: {
    weekday: number;
    ordinal: number;
    start: string;
    end: string;
  }[];
  holidays: string[];
  slotMinutes: number;
  isMuted: boolean;
}

interface CapacityWatch extends BookingRow {
  isActive: boolean;
  fulfilledUtc: string | null;
}
export function scheduledSlots(
  options: Options,
  date: string,
  service?: string,
): Slot[] {
  const duration =
    options.services.find((s) => String(s.id) === service)?.durationMinutes ??
    options.slotMinutes;
  if (
    options.holidays.includes(date) ||
    !Number.isInteger(options.slotMinutes) ||
    options.slotMinutes < 5 ||
    options.slotMinutes > 240 ||
    duration < 5 ||
    duration > 240
  )
    return [];
  const day = (new Date(date + "T12:00:00Z").getUTCDay() + 1) % 7;
  const minutes = (s: string) => {
    const [h, m] = s.split(":").map(Number);
    return h * 60 + m;
  };
  const clock = (m: number) =>
    `${String(Math.floor(m / 60)).padStart(2, "0")}:${String(m % 60).padStart(2, "0")}`;
  const rows: Slot[] = [];
  for (const interval of options.workIntervals
    .filter((i) => i.weekday === day)
    .sort((a, b) => a.ordinal - b.ordinal)) {
    const start = minutes(interval.start),
      end = minutes(interval.end);
    if (!Number.isFinite(start) || !Number.isFinite(end)) continue;
    for (let m = start; m + duration <= end; m += options.slotMinutes)
      rows.push({ start: clock(m), end: clock(m + duration) });
  }
  return rows;
}
function CapacityWatches({
  base,
  options,
  date,
  service,
  availability,
}: {
  base: string;
  options: Options;
  date: string;
  service: string;
  availability: Slot[];
}) {
  const [open, setOpen] = useState(false),
    [selected, setSelected] = useState<Slot | null>(null),
    write = useWrite("customer"),
    q = useApi<CapacityWatch[]>("customer", base + "/capacity-watches");
  useEffect(() => setSelected(null), [date, service, base]);
  const slots = scheduledSlots(options, date, service).filter(
    (s) => !availability.some((a) => a.start === s.start && a.end === s.end),
  );
  return (
    <section className="card form-stack">
      <h2>اطلاع از ظرفیت خالی</h2>
      <button className="secondary" onClick={() => setOpen(!open)}>
        {open ? "بستن" : "اطلاع‌رسانی برای وقت‌های پر"}
      </button>
      {open && (
        <>
          <p className="muted">
            اگر زمان پر خالی شود یک اعلان داخلی دریافت می‌کنید. این کار نوبت
            رزرو نمی‌کند.
          </p>
          {slots.length ? (
            <div className="slot-grid">
              {slots.map((s) => (
                <button
                  type="button"
                  className={selected?.start === s.start ? "selected" : ""}
                  key={s.start}
                  aria-pressed={selected?.start === s.start}
                  onClick={() => setSelected(s)}
                >
                  {time(s.start)}
                  <small>{dayPart(s.start)}</small>
                </button>
              ))}
            </div>
          ) : (
            <Empty>زمان پر در این روز وجود ندارد.</Empty>
          )}
          <Button
            busy={write.isPending}
            disabled={!selected || !service || options.isMuted}
            onClick={() => {
              if (selected)
                write.mutate(
                  {
                    path: base + "/capacity-watches",
                    body: { serviceId: service, date, ...selected },
                  },
                  { onSuccess: () => setSelected(null) },
                );
            }}
          >
            ثبت درخواست اطلاع‌رسانی
          </Button>
        </>
      )}
      {write.isError && <ErrorBox error={write.error} />}
      <QueryState query={q}>
        {(rows) =>
          rows.map((w) => (
            <div className="row spread" key={w.id}>
              <div>
                {w.serviceName}
                <p className="muted">
                  {jalali(w.date)} • {time(w.start)}
                </p>
              </div>
              {w.isActive ? (
                <Button
                  className="secondary small"
                  busy={write.isPending}
                  onClick={() =>
                    write.mutate({
                      path: base + `/capacity-watches/${id(w.id)}/stop`,
                      body: {},
                    })
                  }
                >
                  توقف
                </Button>
              ) : (
                <Badge>غیرفعال</Badge>
              )}
            </div>
          ))
        }
      </QueryState>
    </section>
  );
}

export function Booking() {
  const { role } = useSession();
  const panel = role === "provider" ? "provider" : "customer";
  const [params] = useSearchParams();
  const [business, setBusiness] = useState(params.get("businessId") || ""),
    [service, setService] = useState(""),
    [date, setDate] = useState(today()),
    [slot, setSlot] = useState<Slot | null>(null),
    [editing, setEditing] = useState<string | null>(null),
    [filter, setFilter] = useState("all");
  const base = `/${panel}/businesses/${id(business)}`,
    options = useApi<Options>(
      "customer",
      base + "/booking-options",
      panel === "customer" && !!business,
    ),
    availability = useApi<Slot[]>(
      "customer",
      base +
        `/booking-availability?date=${date}&slots=true${editing ? "&exclude=" + id(editing) : ""}${service ? "&serviceId=" + id(service) : ""}`,
      panel === "customer" && !!business && !!date && !!service,
    ),
    bookings = useApi<BookingRow[]>(panel, base + "/bookings", !!business),
    write = useWrite(panel);
  const [message, setMessage] = useState("");
  useEffect(() => {
    setSlot(null);
    setEditing(null);
    setService("");
  }, [business]);
  useEffect(() => {
    setSlot(null);
  }, [date, service]);
  function submit(e: FormEvent) {
    e.preventDefault();
    if (!slot || !service) return;
    write.mutate(
      {
        path:
          base + "/bookings" + (editing ? `/${id(editing)}/reschedule` : ""),
        body: {
          businessId: business,
          serviceId: service,
          date,
          start: slot.start,
          end: slot.end,
        },
      },
      {
        onSuccess: () => {
          setSlot(null);
          setEditing(null);
          setMessage("درخواست نوبت ثبت شد. تأیید کسب‌وکار لازم است.");
        },
      },
    );
  }
  return (
    <>
      <Heading
        title={
          panel === "customer"
            ? "رزرو و نوبت‌های من"
            : "مدیریت درخواست‌های نوبت"
        }
        description={
          panel === "customer"
            ? "رزرو پس از تأیید کسب‌وکار نهایی می‌شود."
            : "درخواست‌های مشتریان را بررسی کنید."
        }
      />
      <SelectBusiness role={panel} value={business} onChange={setBusiness} />
      {panel === "customer" && business && (
        <section className="card booking-card">
          <h2>{editing ? "تغییر نوبت" : "افزودن وقت جدید"}</h2>
          <form onSubmit={submit} className="form-stack">
            <QueryState query={options}>
              {(opt) => (
                <>
                  <Field label="خدمت">
                    <select
                      value={service}
                      onChange={(e) => setService(e.target.value)}
                      disabled={!!editing}
                      required
                    >
                      <option value="">انتخاب خدمت</option>
                      {opt.services.map((s) => (
                        <option key={s.id} value={s.id}>
                          {s.name}
                        </option>
                      ))}
                    </select>
                  </Field>
                  <PersianDatePicker value={date} onChange={setDate} />
                  <p className="muted">
                    مدت خدمت:{" "}
                    {fa(
                      opt.services.find((s) => String(s.id) === service)
                        ?.durationMinutes ?? opt.slotMinutes,
                    )}{" "}
                    دقیقه
                  </p>
                  <h3>انتخاب ساعت</h3>
                  {service ? (
                    <QueryState query={availability}>
                      {(slots) => {
                        const configured = scheduledSlots(opt, date, service);
                        const visible = configured.length ? configured : slots;
                        return visible.length ? (
                          <div className="slot-grid">
                            {visible.map((s) => {
                              const available = slots.some(
                                (a) => a.start === s.start && a.end === s.end,
                              );
                              return (
                                <button
                                  type="button"
                                  disabled={!available}
                                  className={
                                    slot?.start === s.start ? "selected" : ""
                                  }
                                  aria-pressed={slot?.start === s.start}
                                  aria-label={`${time(s.start)} ${available ? "آزاد" : "پر"}`}
                                  key={s.start}
                                  onClick={() => setSlot(s)}
                                >
                                  <strong>{time(s.start)}</strong>
                                  <small>{dayPart(s.start)}</small>
                                </button>
                              );
                            })}
                          </div>
                        ) : (
                          <Empty>در روز انتخاب‌شده زمان آزاد وجود ندارد.</Empty>
                        );
                      }}
                    </QueryState>
                  ) : (
                    <Empty>ابتدا خدمت را انتخاب کنید.</Empty>
                  )}
                  <Button
                    type="submit"
                    busy={write.isPending}
                    disabled={
                      !service ||
                      !slot ||
                      !availability.data?.some(
                        (s) => s.start === slot.start && s.end === slot.end,
                      )
                    }
                  >
                    تأیید و ارسال درخواست
                  </Button>
                  {editing && (
                    <button
                      type="button"
                      className="secondary"
                      onClick={() => setEditing(null)}
                    >
                      صرف‌نظر از تغییر
                    </button>
                  )}
                </>
              )}
            </QueryState>
          </form>
        </section>
      )}
      {panel === "customer" &&
        business &&
        options.data &&
        availability.data && (
          <CapacityWatches
            base={base}
            options={options.data}
            date={date}
            service={service}
            availability={availability.data}
          />
        )}
      {message && (
        <p className="success" role="status">
          {message}
        </p>
      )}
      {write.isError && <ErrorBox error={write.error} />}
      <div className="chips">
        {["all", "pending", "accepted", "rejected", "cancelled"].map((f) => (
          <button
            key={f}
            className={filter === f ? "selected" : ""}
            onClick={() => setFilter(f)}
          >
            {f === "all" ? "همه" : statusLabel(f)}
          </button>
        ))}
      </div>
      {business && (
        <QueryState query={bookings}>
          {(rows) => {
            const visible = rows.filter(
              (b) => filter === "all" || b.status === filter,
            );
            return visible.length ? (
              visible.map((b) => (
                <article className="card" data-booking-id={b.id} key={b.id}>
                  <div className="row spread">
                    <h3>{b.serviceName}</h3>
                    <Badge
                      tone={
                        b.status === "accepted"
                          ? "good"
                          : b.status === "pending"
                            ? "warn"
                            : "neutral"
                      }
                    >
                      {statusLabel(b.status)}
                    </Badge>
                  </div>
                  {b.customerName && <p>{b.customerName}</p>}
                  <p className="muted">
                    {jalali(b.date)} • {time(b.start)} تا {time(b.end)}
                  </p>
                  {["pending", "accepted"].includes(b.status) && (
                    <div className="row wrap">
                      {panel === "provider" && b.status === "pending" && (
                        <>
                          <Button
                            busy={write.isPending}
                            onClick={() =>
                              write.mutate({
                                path: base + `/bookings/${id(b.id)}/status`,
                                body: { status: "accepted" },
                              })
                            }
                          >
                            تأیید
                          </Button>
                          <Button
                            className="secondary"
                            busy={write.isPending}
                            onClick={() =>
                              write.mutate({
                                path: base + `/bookings/${id(b.id)}/status`,
                                body: { status: "rejected" },
                              })
                            }
                          >
                            رد
                          </Button>
                        </>
                      )}
                      {panel === "customer" && (
                        <button
                          className="secondary"
                          disabled={b.serviceOffered === false}
                          onClick={() => {
                            setEditing(b.id);
                            setService(b.businessServiceId);
                            setDate(b.date);
                            setSlot(null);
                            window.scrollTo({ top: 0, behavior: "smooth" });
                          }}
                        >
                          تغییر نوبت
                        </button>
                      )}
                      <Button
                        className="danger"
                        busy={write.isPending}
                        onClick={() => {
                          if (confirm("نوبت لغو شود؟"))
                            write.mutate({
                              path:
                                base +
                                `/bookings/${id(b.id)}/${panel === "customer" ? "cancel" : "status"}`,
                              body:
                                panel === "customer"
                                  ? {}
                                  : { status: "cancelled" },
                            });
                        }}
                      >
                        لغو نوبت
                      </Button>
                    </div>
                  )}
                  {panel === "customer" &&
                    b.serviceOffered === false &&
                    ["pending", "accepted"].includes(b.status) && (
                      <p className="muted">
                        این خدمت دیگر ارائه نمی‌شود. نوبت ثبت‌شده محفوظ است؛
                        تغییر زمان امکان‌پذیر نیست.
                      </p>
                    )}
                  {panel === "customer" &&
                    ["pending", "accepted"].includes(b.status) &&
                    b.date >= today() && (
                      <AppointmentReminder
                        path={base + `/bookings/${id(b.id)}/reminder`}
                      />
                    )}
                </article>
              ))
            ) : (
              <Empty>نوبتی در این فهرست ثبت نشده است.</Empty>
            );
          }}
        </QueryState>
      )}
    </>
  );
}
