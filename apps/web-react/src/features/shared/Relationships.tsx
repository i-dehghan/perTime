import { useState, useEffect } from "react";
import { useSearchParams } from "react-router-dom";
import { operations, id } from "../../lib/api";
import { useApi, useWrite } from "../../lib/query";
import { jalali, mobile, statusLabel, validMobile } from "../../lib/locale";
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
import { useSession } from "../auth/Session";
import { CodeScanner, GrantView, type Grant } from "./QR";
interface CustomerRequest {
  relationshipId: string;
  businessId: string;
  businessName: string;
  state: string;
  requestedUtc: string;
}
interface ProviderRequest {
  id: string;
  state: string;
  mobileHint: string;
  requestedUtc: string;
  displayName?: string;
}
export function Relationships() {
  const { role } = useSession();
  return role === "provider" ? (
    <ProviderRelationships />
  ) : (
    <CustomerRelationships />
  );
}
function ProviderRelationships() {
  const [params] = useSearchParams();
  const [business, setBusiness] = useState(params.get("businessId") || ""),
    [phone, setPhone] = useState(""),
    [grant, setGrant] = useState<Grant | null>(null),
    [busy, setBusy] = useState(false),
    [error, setError] = useState<unknown>(null);
  const base = `/provider/businesses/${id(business)}/relationships`,
    rows = useApi<ProviderRequest[]>("provider", base, !!business),
    write = useWrite("provider");
  useEffect(() => {
    setGrant(null);
  }, [business]);
  return (
    <>
      <Heading
        title="درخواست‌های ارتباط"
        description="دعوت مشتری فقط پس از رضایت صریح مشتری به عضویت تبدیل می‌شود."
      />
      <SelectBusiness role="provider" value={business} onChange={setBusiness} />
      {business && (
        <>
          <section className="card form-stack">
            <h2>افزودن مشتری با شماره موبایل</h2>
            <Field label="شماره موبایل مشتری">
              <input
                dir="ltr"
                type="tel"
                value={phone}
                onChange={(e) => setPhone(e.target.value)}
              />
            </Field>
            <Button
              busy={write.isPending}
              disabled={!validMobile(phone)}
              onClick={() =>
                write.mutate(
                  { path: base, body: { mobile: mobile(phone) } },
                  { onSuccess: () => setPhone("") },
                )
              }
            >
              ارسال درخواست ارتباط
            </Button>
            <hr />
            <h2>دعوت با QR</h2>
            <Button
              className="secondary"
              busy={busy}
              onClick={async () => {
                setBusy(true);
                setError(null);
                setGrant(null);
                try {
                  setGrant(
                    await operations.post<Grant>(
                      "provider",
                      base + "/qr/issue",
                      {},
                    ),
                  );
                } catch (e) {
                  setError(e);
                } finally {
                  setBusy(false);
                }
              }}
            >
              ایجاد کد دعوت یک‌بارمصرف
            </Button>
            {grant && <GrantView grant={grant} />}
          </section>
          {error !== null && <ErrorBox error={error} />}{" "}
          {write.isError && <ErrorBox error={write.error} />}
          <QueryState query={rows}>
            {(items) =>
              items.length ? (
                items.map((r) => (
                  <article className="card" key={r.id}>
                    <div className="row spread">
                      <strong>{r.displayName || r.mobileHint}</strong>
                      <Badge>{statusLabel(r.state)}</Badge>
                    </div>
                    <p className="muted">{jalali(r.requestedUtc)}</p>
                  </article>
                ))
              ) : (
                <Empty>درخواستی ثبت نشده است.</Empty>
              )
            }
          </QueryState>
        </>
      )}
    </>
  );
}
function CustomerRelationships() {
  const [token, setToken] = useState("");
  const [message, setMessage] = useState("");
  const rows = useApi<CustomerRequest[]>("customer", "/customer/relationships"),
    write = useWrite("customer");
  return (
    <>
      <Heading
        title="عضویت و رضایت"
        description="پیش از عضویت، درخواست کسب‌وکار را بررسی کنید."
      />
      <section className="card form-stack">
        <h2>دعوت با QR</h2>
        <CodeScanner onCode={setToken} />
        <Field label="کد دعوت">
          <textarea
            dir="ltr"
            value={token}
            onChange={(e) => setToken(e.target.value)}
            rows={2}
          />
        </Field>
        <Button
          busy={write.isPending}
          disabled={!/^pertime:invite:v1:[A-Za-z0-9_-]{43}$/.test(token.trim())}
          onClick={() =>
            write.mutate(
              {
                path: "/customer/relationships/qr/redeem",
                body: { code: token.trim() },
              },
              {
                onSuccess: () => {
                  setToken("");
                  setMessage(
                    "درخواست ارتباط ثبت شد؛ اکنون آن را بررسی و تأیید کنید.",
                  );
                },
              },
            )
          }
        >
          ثبت درخواست دعوت
        </Button>
      </section>
      {message && (
        <p className="success" role="status">
          {message}
        </p>
      )}
      {write.isError && <ErrorBox error={write.error} />}
      <QueryState query={rows}>
        {(items) =>
          items.length ? (
            items.map((r) => (
              <article className="card" key={r.relationshipId}>
                <div className="row spread">
                  <h3>{r.businessName}</h3>
                  <Badge tone={r.state === "granted" ? "good" : "neutral"}>
                    {statusLabel(r.state)}
                  </Badge>
                </div>
                <p className="muted">{jalali(r.requestedUtc)}</p>
                {["pending", "granted"].includes(r.state) && (
                  <div className="row wrap">
                    {(r.state === "pending"
                      ? ["granted", "rejected"]
                      : ["revoked"]
                    ).map((state) => (
                      <Button
                        className={
                          state === "granted" ? "primary" : "secondary"
                        }
                        key={state}
                        busy={write.isPending}
                        onClick={() => {
                          if (
                            confirm(
                              state === "granted"
                                ? `با عضویت و دسترسی ${r.businessName} به اطلاعات مربوط به خدمات موافقید؟`
                                : "از این تصمیم مطمئن هستید؟",
                            )
                          )
                            write.mutate({
                              path: `/customer/relationships/${id(r.relationshipId)}/decision`,
                              body: { state },
                            });
                        }}
                      >
                        {state === "granted"
                          ? "تأیید عضویت"
                          : state === "rejected"
                            ? "رد درخواست"
                            : "لغو رضایت"}
                      </Button>
                    ))}
                  </div>
                )}
              </article>
            ))
          ) : (
            <Empty>درخواست ارتباطی ثبت نشده است.</Empty>
          )
        }
      </QueryState>
    </>
  );
}
export function CheckIn() {
  const { role } = useSession(),
    panel = role === "provider" ? "provider" : "customer";
  const [business, setBusiness] = useState(""),
    [code, setCode] = useState(""),
    [grant, setGrant] = useState<Grant | null>(null),
    [receipt, setReceipt] = useState<{
      displayName: string;
      redeemedUtc: string;
    } | null>(null),
    [error, setError] = useState<unknown>(null),
    [busy, setBusy] = useState(false);
  const base = `/${panel}/businesses/${id(business)}/check-in`;
  useEffect(() => {
    setGrant(null);
    setCode("");
    setReceipt(null);
  }, [business]);
  async function process() {
    setBusy(true);
    setError(null);
    try {
      if (panel === "customer")
        setGrant(await operations.post<Grant>(panel, base + "/issue", {}));
      else {
        setReceipt(
          await operations.post(panel, base + "/redeem", { code: code.trim() }),
        );
        setCode("");
      }
    } catch (e) {
      setError(e);
    } finally {
      setBusy(false);
    }
  }
  return (
    <>
      <Heading
        title={panel === "customer" ? "کد پذیرش من" : "پذیرش مشتری"}
        description="کد یک‌بارمصرف فقط برای کسب‌وکار انتخاب‌شده معتبر است."
      />
      <SelectBusiness role={panel} value={business} onChange={setBusiness} />
      {business && (
        <section className="card form-stack">
          {panel === "provider" && (
            <>
              <CodeScanner onCode={setCode} />
              <Field label="کد پذیرش">
                <textarea
                  dir="ltr"
                  rows={2}
                  value={code}
                  onChange={(e) => setCode(e.target.value)}
                />
              </Field>
            </>
          )}
          <Button
            busy={busy}
            disabled={panel === "provider" && !code.trim()}
            onClick={() => void process()}
          >
            {panel === "customer" ? "ایجاد کد پذیرش" : "تأیید پذیرش"}
          </Button>
          {grant && <GrantView grant={grant} />}{" "}
          {receipt && (
            <div className="success">
              پذیرش {receipt.displayName} ثبت شد. {jalali(receipt.redeemedUtc)}
            </div>
          )}
          {error !== null && <ErrorBox error={error} />}
        </section>
      )}
    </>
  );
}
