import { useState, useRef } from "react";
import { Link, useNavigate, useParams } from "react-router-dom";
import { useApi, useWrite } from "../../lib/query";
import { operations, id, type Role, type Business } from "../../lib/api";
import { useSession } from "../auth/Session";
import {
  Badge,
  Button,
  Empty,
  ErrorBox,
  Field,
  Heading,
  QueryState,
  SelectBusiness,
} from "./ui";
import { fa, ascii, jalali, statusLabel } from "../../lib/locale";
interface Plan {
  id: string;
  name: string;
  durationDays: number;
  priceRial: number | string;
  isActive: boolean;
}
interface Subscription {
  id: string;
  planName: string;
  state: string;
  priceRial: number | string;
  startsUtc: string;
  endsUtc: string;
  source: string;
}
interface Delivery {
  id: string;
  state: string;
  chargeRial: string;
  createdUtc: string;
  completedUtc?: string | null;
  providerMessageId?: string | null;
  businessId?: string;
}
const deliveryState = (s: string) =>
  (
    ({
      sending: "در حال ارسال",
      unknown: "وضعیت نامشخص؛ نیازمند پیگیری",
      accepted: "پذیرش تأییدشده سرویس پیامک",
      cancelled: "لغو شده",
      pending: "در انتظار ارسال",
      failed: "ناموفق",
    }) as Record<string, string>
  )[s] || s;
interface Wallet {
  balanceRial: string;
  availableRial: string;
  reservedRial: string;
  smsTransportEnabled: boolean;
  deliveries: Delivery[];
  entries: {
    id: string;
    kind: string;
    amountRial: string;
    balanceAfterRial: string;
    createdUtc: string;
    gateway: string;
  }[];
}
interface Payment {
  id: string;
  purpose: string;
  gateway: string;
  amountRial: string;
  state: string;
  createdUtc: string;
}
interface Checkout {
  intentId: string;
  businessName: string;
  businessId: string;
  purpose: string;
  amountRial: string;
  planName: string | null;
  state: string;
  gatewayState: string;
  reference: string | null;
}
const money = (n: number | string) => {
  try {
    return new Intl.NumberFormat("fa-IR").format(BigInt(n)) + " ریال";
  } catch {
    return "—";
  }
};
const settlement = (s: string) =>
  ({
    settled: "پرداخت تأییدشده",
    failed: "پرداخت ناموفق",
    bound: "در انتظار تأیید درگاه",
    created: "درخواست ثبت‌شده",
  })[s] || s;
const source = (s: string) => (s === "pertime-sandbox" ? "درگاه آزمایشی" : s);
function BusinessChoice({
  value,
  onChange,
}: {
  value: string;
  onChange: (v: string) => void;
}) {
  const { role } = useSession();
  const q = useApi<{ id: string | number; name: string }[]>(
    "admin",
    "/admin/subscription-businesses",
    role === "admin",
  );
  return role === "admin" ? (
    <QueryState query={q}>
      {(rows) => (
        <Field label="کسب‌وکار">
          <select value={value} onChange={(e) => onChange(e.target.value)}>
            <option value="">انتخاب کسب‌وکار</option>
            {rows.map((b) => (
              <option key={b.id} value={b.id}>
                {b.name}
              </option>
            ))}
          </select>
        </Field>
      )}
    </QueryState>
  ) : (
    <SelectBusiness role="provider" value={value} onChange={onChange} />
  );
}
function CheckoutButton({
  business,
  purpose,
  amount,
  planId,
  label,
}: {
  business: string;
  purpose: "wallet" | "subscription";
  amount?: string;
  planId?: string;
  label: string;
}) {
  const cap = useApi<{
      sandboxEnabled: boolean;
      liveGatewayConfigured: boolean;
    }>("provider", "/provider/payment-capabilities"),
    navigate = useNavigate(),
    [busy, setBusy] = useState(false),
    [error, setError] = useState<unknown>(null),
    key = useRef<string | null>(null);
  return (
    <QueryState query={cap}>
      {(c) =>
        c.sandboxEnabled ? (
          <>
            <p className="muted">
              درگاه آزمایشی؛ هیچ مبلغ واقعی جابه‌جا نمی‌شود.
            </p>
            <Button
              busy={busy}
              disabled={
                !business ||
                (purpose === "wallet"
                  ? !amount || !/^\d+$/.test(amount) || BigInt(amount) <= 0n
                  : !planId)
              }
              onClick={async () => {
                setBusy(true);
                setError(null);
                key.current ??= crypto.randomUUID();
                try {
                  const result = await operations.post<{ intentId: string }>(
                    "provider",
                    `/provider/businesses/${id(business)}/payment-checkout`,
                    {
                      purpose,
                      amountRial: amount,
                      planId,
                      requestId: key.current,
                    },
                  );
                  key.current = null;
                  navigate(`/provider/payment-checkout/${id(result.intentId)}`);
                } catch (e) {
                  setError(e);
                } finally {
                  setBusy(false);
                }
              }}
            >
              {label}
            </Button>
            {error !== null && <ErrorBox error={error} />}
          </>
        ) : (
          <p className="muted">درگاه پرداخت واقعی هنوز پیکربندی نشده است.</p>
        )
      }
    </QueryState>
  );
}
export function PaymentCheckout() {
  const { intent } = useParams(),
    base = "/provider/payment-checkout/" + id(intent),
    query = useApi<Checkout>("provider", base),
    write = useWrite("provider");
  return (
    <>
      <Heading
        title="درگاه پرداخت آزمایشی"
        description="هیچ پول واقعی منتقل نمی‌شود."
      />
      <QueryState query={query}>
        {(c) => (
          <section className="card form-stack">
            <h2>{c.businessName}</h2>
            <p>{c.purpose === "wallet" ? "شارژ کیف پول" : c.planName}</p>
            <strong>{money(c.amountRial)}</strong>
            <Badge>{settlement(c.state)}</Badge>
            {["created", "bound"].includes(c.state) && (
              <>
                <Button
                  busy={write.isPending}
                  onClick={() =>
                    write.mutate({
                      path: base + "/decision",
                      body: { decision: "paid" },
                    })
                  }
                >
                  تأیید پرداخت
                </Button>
                <Button
                  className="danger"
                  busy={write.isPending}
                  onClick={() =>
                    write.mutate({
                      path: base + "/decision",
                      body: { decision: "failed" },
                    })
                  }
                >
                  پرداخت ناموفق
                </Button>
              </>
            )}
            {c.reference && <p>کد پیگیری: {c.reference}</p>}
            {["settled", "failed"].includes(c.state) && (
              <Link
                className="primary"
                to={
                  c.purpose === "wallet"
                    ? "/provider/wallets"
                    : "/provider/subscriptions"
                }
              >
                بازگشت به پرتایم
              </Link>
            )}
            {write.isError && <ErrorBox error={write.error} />}
          </section>
        )}
      </QueryState>
    </>
  );
}
export function Subscriptions() {
  const { role } = useSession(),
    [business, setBusiness] = useState(""),
    [plan, setPlan] = useState(""),
    [editing, setEditing] = useState(""),
    [name, setName] = useState(""),
    [days, setDays] = useState(30),
    [price, setPrice] = useState(""),
    [active, setActive] = useState(true),
    plans = useApi<Plan[]>(role, `/${role}/plans`),
    rows = useApi<Subscription[]>(
      role,
      `/${role}/businesses/${id(business)}/subscriptions`,
      !!business,
    ),
    write = useWrite(role);
  return (
    <>
      <Heading title="اشتراک و پلن‌ها" />
      {role === "admin" && (
        <form
          className="card admin-form"
          onSubmit={(e) => {
            e.preventDefault();
            write.mutate(
              {
                path: "/admin/plans" + (editing ? "/" + id(editing) : ""),
                body: {
                  name,
                  durationDays: days,
                  priceRial: ascii(price),
                  isActive: active,
                },
              },
              {
                onSuccess: () => {
                  setEditing("");
                  setName("");
                  setPrice("");
                },
              },
            );
          }}
        >
          <Field label="عنوان پلن">
            <input
              required
              value={name}
              onChange={(e) => setName(e.target.value)}
            />
          </Field>
          <Field label="مدت (روز)">
            <input
              type="number"
              min="1"
              max="3650"
              required
              value={days}
              onChange={(e) => setDays(+e.target.value)}
            />
          </Field>
          <Field label="مبلغ (ریال)">
            <input
              inputMode="numeric"
              required
              value={price}
              onChange={(e) =>
                setPrice(ascii(e.target.value).replace(/\D/g, ""))
              }
            />
          </Field>
          <label className="row">
            <input
              type="checkbox"
              checked={active}
              onChange={(e) => setActive(e.target.checked)}
            />
            فعال
          </label>
          <Button type="submit" busy={write.isPending}>
            ذخیره پلن
          </Button>
        </form>
      )}
      {write.isError && <ErrorBox error={write.error} />}
      <BusinessChoice value={business} onChange={setBusiness} />
      <QueryState query={plans}>
        {(items) =>
          items.length ? (
            items.map((p) => (
              <article className="card" key={p.id}>
                <div className="row spread">
                  <h3>{p.name}</h3>
                  <Badge>{p.isActive ? "فعال" : "غیرفعال"}</Badge>
                </div>
                <p>
                  {fa(p.durationDays)} روز • {money(p.priceRial)}
                </p>
                {role === "admin" ? (
                  <button
                    className="secondary"
                    onClick={() => {
                      setEditing(p.id);
                      setName(p.name);
                      setDays(p.durationDays);
                      setPrice(String(p.priceRial));
                      setActive(p.isActive);
                    }}
                  >
                    ویرایش
                  </button>
                ) : (
                  <button
                    aria-pressed={plan === p.id}
                    className={plan === p.id ? "primary" : "secondary"}
                    onClick={() => setPlan(p.id)}
                  >
                    انتخاب پلن
                  </button>
                )}
              </article>
            ))
          ) : (
            <Empty>پلن فعالی وجود ندارد.</Empty>
          )
        }
      </QueryState>
      {role === "provider" && plan && business && (
        <CheckoutButton
          key={business + ":" + plan}
          business={business}
          purpose="subscription"
          planId={plan}
          label="ادامه به درگاه پرداخت"
        />
      )}
      {business && (
        <>
          <h2>تاریخچه اشتراک‌ها</h2>
          <QueryState query={rows}>
            {(items) =>
              items.length ? (
                items.map((s) => (
                  <article className="card" key={s.id}>
                    <h3>{s.planName}</h3>
                    <Badge>{statusLabel(s.state)}</Badge>
                    <p>
                      {jalali(s.startsUtc)} تا {jalali(s.endsUtc)}
                    </p>
                    <p>
                      {money(s.priceRial)} • {source(s.source)}
                    </p>
                  </article>
                ))
              ) : (
                <Empty>اشتراکی ثبت نشده است.</Empty>
              )
            }
          </QueryState>
        </>
      )}
    </>
  );
}
export function Wallets() {
  const { role } = useSession(),
    [business, setBusiness] = useState(""),
    [amount, setAmount] = useState(""),
    [tariffAmount, setTariffAmount] = useState(""),
    tariff = useApi<{ tariff: { amountRial: string } | null }>(
      role,
      `/${role}/sms-tariff`,
    ),
    wallet = useApi<Wallet>(
      role,
      `/${role}/businesses/${id(business)}/sms-wallet`,
      !!business,
    ),
    payments = useApi<Payment[]>(
      role,
      `/${role}/businesses/${id(business)}/payments`,
      !!business,
    ),
    write = useWrite(role);
  return (
    <>
      <Heading title="کیف پول پیامکی" />
      <QueryState query={tariff}>
        {(t) => (
          <section className="card">
            <p>
              تعرفه فعلی: {t.tariff ? money(t.tariff.amountRial) : "تعریف نشده"}
            </p>
            {role === "admin" && (
              <form
                className="form-stack"
                onSubmit={(e) => {
                  e.preventDefault();
                  write.mutate({
                    path: "/admin/sms-tariff",
                    body: { amountRial: tariffAmount },
                  });
                }}
              >
                <Field label="تعرفه جدید (ریال)">
                  <input
                    inputMode="numeric"
                    required
                    value={tariffAmount}
                    onChange={(e) =>
                      setTariffAmount(ascii(e.target.value).replace(/\D/g, ""))
                    }
                  />
                </Field>
                <Button busy={write.isPending} type="submit">
                  ذخیره تعرفه
                </Button>
              </form>
            )}
          </section>
        )}
      </QueryState>
      {write.isError && <ErrorBox error={write.error} />}
      <BusinessChoice value={business} onChange={setBusiness} />
      {business && (
        <>
          <QueryState query={wallet}>
            {(w) => (
              <section className="card wallet-balance">
                <p>اعتبار کیف پول</p>
                <h1>{money(w.balanceRial)}</h1>
                <p>
                  قابل استفاده: {money(w.availableRial)} • رزرو شده:{" "}
                  {money(w.reservedRial)}
                </p>
                {!w.smsTransportEnabled && (
                  <p className="muted">
                    ارسال پیامک یادآوری هنوز فعال نشده است.
                  </p>
                )}
                <h2>گردش حساب</h2>
                {w.entries.length ? (
                  w.entries.map((e) => (
                    <article className="card" key={e.id}>
                      <div className="row spread">
                        <strong>{money(e.amountRial)}</strong>
                        <Badge>
                          {e.kind === "credit"
                            ? "افزایش اعتبار"
                            : "کاهش اعتبار"}
                        </Badge>
                      </div>
                      <small>
                        {jalali(e.createdUtc)} • {source(e.gateway)}
                      </small>
                    </article>
                  ))
                ) : (
                  <Empty>گردش حسابی ثبت نشده است.</Empty>
                )}
                <h2>وضعیت پیامک‌ها</h2>
                {w.deliveries?.length ? (
                  w.deliveries.map((d) => (
                    <article className="card" key={d.id}>
                      <div className="row spread">
                        <Badge
                          tone={
                            d.state === "accepted"
                              ? "good"
                              : d.state === "unknown"
                                ? "warn"
                                : "neutral"
                          }
                        >
                          {deliveryState(d.state)}
                        </Badge>
                        <strong>{money(d.chargeRial)}</strong>
                      </div>
                      <small>{jalali(d.createdUtc)}</small>
                      {d.providerMessageId && (
                        <p className="muted">
                          شناسه سرویس پیامک: {d.providerMessageId}
                        </p>
                      )}
                    </article>
                  ))
                ) : (
                  <Empty>درخواست پیامکی ثبت نشده است.</Empty>
                )}
              </section>
            )}
          </QueryState>
          {role === "provider" && (
            <section className="card form-stack">
              <Field label="مبلغ شارژ (ریال)">
                <input
                  inputMode="numeric"
                  value={amount}
                  onChange={(e) =>
                    setAmount(ascii(e.target.value).replace(/\D/g, ""))
                  }
                />
              </Field>
              <CheckoutButton
                key={business + ":" + amount}
                business={business}
                purpose="wallet"
                amount={amount}
                label="ادامه به درگاه پرداخت"
              />
            </section>
          )}
          <h2>تاریخچه پرداخت‌ها</h2>
          <QueryState query={payments}>
            {(items) =>
              items.length ? (
                items.map((p) => (
                  <article className="card" key={p.id}>
                    <div className="row spread">
                      <strong>{money(p.amountRial)}</strong>
                      <Badge>{settlement(p.state)}</Badge>
                    </div>
                    <small>
                      {source(p.gateway)} • {jalali(p.createdUtc)}
                    </small>
                  </article>
                ))
              ) : (
                <Empty>پرداختی ثبت نشده است.</Empty>
              )
            }
          </QueryState>
        </>
      )}
    </>
  );
}
interface Financial {
  from: string;
  through: string;
  walletBalanceRial: string;
  availableRial: string;
  reservedRial: string;
  smsSettledRial: string;
  smsTransportEnabled: boolean;
  smsRows: Delivery[];
  smsAttemptCount: number;
  smsStates: { state: string; count: number }[];
  verifiedFunding: {
    gateway: string;
    purpose: string;
    count: number;
    amountRial: string;
  }[];
}
export function FinancialReport() {
  const [days, setDays] = useState("30"),
    q = useApi<Financial>(
      "admin",
      `/admin/financial-report?days=${days}&page=1&size=25`,
    );
  return (
    <>
      <Heading title="گزارش مالی و پیامک" />
      <Field label="دوره گزارش">
        <select value={days} onChange={(e) => setDays(e.target.value)}>
          <option value="7">۷ روز</option>
          <option value="30">۳۰ روز</option>
          <option value="90">۹۰ روز</option>
        </select>
      </Field>
      <QueryState query={q}>
        {(f) => (
          <>
            <p>
              {jalali(f.from)} تا {jalali(f.through)}
            </p>
            <div className="metrics">
              {[
                ["موجودی کیف پول", f.walletBalanceRial],
                ["قابل استفاده", f.availableRial],
                ["رزرو شده", f.reservedRial],
                ["هزینه پیامک", f.smsSettledRial],
              ].map(([label, v]) => (
                <article className="metric" key={label}>
                  <span>{label}</span>
                  <strong>{money(v)}</strong>
                </article>
              ))}
            </div>
            <section className="card">
              <h2>تأمین مالی تأییدشده درگاه</h2>
              {f.verifiedFunding.length ? (
                f.verifiedFunding.map((r) => (
                  <div className="row spread" key={r.gateway + r.purpose}>
                    <span>
                      {source(r.gateway)} •{" "}
                      {r.purpose === "wallet" ? "کیف پول" : "اشتراک"}
                    </span>
                    <Badge>{fa(r.count)} پرداخت</Badge>
                    <strong>{money(r.amountRial)}</strong>
                  </div>
                ))
              ) : (
                <Empty>پرداخت تأییدشده‌ای ثبت نشده است.</Empty>
              )}
            </section>
            <section className="card">
              <h2>گزارش وضعیت پیامک ({fa(f.smsAttemptCount ?? 0)})</h2>
              {f.smsStates?.map((r) => (
                <p className="row spread" key={r.state}>
                  <span>{deliveryState(r.state)}</span>
                  <Badge>{fa(r.count)}</Badge>
                </p>
              ))}
              {f.smsRows?.length ? (
                f.smsRows.map((r) => (
                  <div className="row spread" key={r.id}>
                    <Badge>{deliveryState(r.state)}</Badge>
                    <span>{money(r.chargeRial)}</span>
                    <small>{jalali(r.createdUtc)}</small>
                  </div>
                ))
              ) : (
                <Empty>درخواستی ثبت نشده است.</Empty>
              )}
            </section>
            {!f.smsTransportEnabled && (
              <p className="muted">
                هیچ ارسال پیامک یادآوری واقعی در این نسخه انجام نمی‌شود.
              </p>
            )}
          </>
        )}
      </QueryState>
    </>
  );
}
