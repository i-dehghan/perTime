import { useEffect, useState, type FormEvent } from "react";
import { useLocation, useNavigate, Link, useParams } from "react-router-dom";
import { useQueryClient } from "@tanstack/react-query";
import { ArrowRight, Building2, ShieldCheck, UserRound } from "lucide-react";
import {
  identity,
  type Identity,
  type AccessMode,
  type OtpChallenge,
  type Role,
} from "../../lib/api";
import { ascii, fa, mobile, validMobile } from "../../lib/locale";
import { Button, ErrorBox, Field } from "../shared/ui";
import { useIdentity } from "./Session";
export const labels = {
  customer: "مشتریان",
  provider: "کسب‌وکارها",
  admin: "مدیریت",
};
export function Brand() {
  return (
    <div className="brand">
      <img src="/customer-splash-mark.svg" alt="" />
      <img src="/customer-splash-wordmark.svg" alt="پرتایم" />
    </div>
  );
}
export function Entry() {
  return (
    <main className="login-page">
      <Brand />
      <h1>به پرتایم خوش آمدید</h1>
      <p className="muted">مدیریت هوشمند، ارتباط ساده و نوبت‌های منظم</p>
      <div className="portal-list">
        {(["customer", "provider", "admin"] as const).map((role, i) => {
          const Icon = [UserRound, Building2, ShieldCheck][i];
          return (
            <Link className="portal" key={role} to={`/login/${role}`}>
              <Icon size={28} />
              <div>
                <strong>پنل {labels[role]}</strong>
                <p>ورود به حساب</p>
              </div>
            </Link>
          );
        })}
      </div>
    </main>
  );
}
export function fixtureOtp(allowed: boolean, value: unknown): string {
  return allowed && typeof value === "string" && /^[0-9]{4}$/.test(value)
    ? value
    : "";
}
export function Login() {
  const p = useParams();
  const role: Role =
    p.role === "provider" || p.role === "admin" ? p.role : "customer";
  return <LoginPanel key={role} role={role} />;
}
function LoginPanel({ role }: { role: Role }) {
  const qc = useQueryClient(),
    navigate = useNavigate(),
    loc = useLocation(),
    existing = useIdentity(role);
  const [fixture, setFixture] = useState(false),
    [phone, setPhone] = useState(""),
    [name, setName] = useState(""),
    [register, setRegister] = useState(false),
    [username, setUsername] = useState(""),
    [password, setPassword] = useState(""),
    [otp, setOtp] = useState(""),
    [challenge, setChallenge] = useState<OtpChallenge | null>(null),
    [resendAt, setResendAt] = useState(0),
    [seconds, setSeconds] = useState(0),
    [busy, setBusy] = useState(false),
    [error, setError] = useState<unknown>(null);
  const target =
    typeof loc.state?.returnTo === "string" &&
    loc.state.returnTo.startsWith("/" + role)
      ? loc.state.returnTo
      : "/" + role;
  useEffect(() => {
    if (existing.data?.role === role) navigate(target, { replace: true });
  }, [existing.data, role, navigate, target]);
  useEffect(() => {
    const tick = () =>
      setSeconds(Math.max(0, Math.ceil((resendAt - Date.now()) / 1000)));
    tick();
    const timer = setInterval(tick, 1000);
    return () => clearInterval(timer);
  }, [resendAt]);
  async function requestCode() {
    setOtp("");
    setBusy(true);
    setError(null);
    try {
      const mode = await identity.get<AccessMode>(role, "/access-mode");
      const result = await identity.post<OtpChallenge>(role, "/otp/request", {
        mobile: mobile(phone),
        role,
      });
      setChallenge({
        challengeId: result.challengeId,
        resendSeconds: result.resendSeconds,
        expiresSeconds: result.expiresSeconds,
      });
      const code = fixtureOtp(
        mode.testAuthentication === true,
        result.testCode,
      );
      setFixture(code !== "");
      setOtp(code);
      setResendAt(Date.now() + result.resendSeconds * 1000);
    } catch (e) {
      setError(e);
    } finally {
      setBusy(false);
    }
  }
  async function signIn(e: FormEvent) {
    e.preventDefault();
    if (busy) return;
    if (role !== "admin" && !challenge) {
      await requestCode();
      return;
    }
    setBusy(true);
    setError(null);
    try {
      const result =
        role === "admin"
          ? await identity.post<Identity>(role, "/admin/login", {
              username,
              password,
            })
          : await identity.post<Identity>(
              role,
              register ? `/${role}/register` : "/otp/verify",
              {
                mobile: mobile(phone),
                role,
                challengeId: challenge?.challengeId,
                code: otp,
                displayName: register ? name.trim() : undefined,
              },
            );
      if (result.role !== role) throw new Error("نقش حساب معتبر نیست.");
      await qc.cancelQueries({ queryKey: [role] });
      qc.removeQueries({ queryKey: [role] });
      qc.setQueryData([role, "identity"], result);
      navigate(target, { replace: true });
    } catch (e) {
      setError(e);
    } finally {
      setBusy(false);
    }
  }
  return (
    <main className={"login-page " + role}>
      {!document.documentElement.dataset.panel && (
        <Link to="/" className="back-link">
          <ArrowRight size={18} /> انتخاب پنل
        </Link>
      )}
      <Brand />
      <h1>{challenge ? "تأیید شماره موبایل" : `ورود ${labels[role]}`}</h1>
      <p className="muted">
        {challenge
          ? fixture
            ? "کد چهار رقمی ورود آماده است؛ برای ورود تأیید کنید."
            : `کد چهار رقمی ارسال شده به ${fa(mobile(phone))} را وارد کنید.`
          : role === "admin"
            ? "نام کاربری و گذرواژه خود را وارد کنید."
            : "برای ادامه، شماره موبایل خود را وارد کنید."}
      </p>
      <form onSubmit={signIn} className="form-stack">
        {role === "admin" ? (
          <>
            <Field label="نام کاربری">
              <input
                autoComplete="username"
                required
                value={username}
                onChange={(e) => setUsername(e.target.value)}
              />
            </Field>
            <Field label="گذرواژه">
              <input
                type="password"
                autoComplete="current-password"
                required
                value={password}
                onChange={(e) => setPassword(e.target.value)}
              />
            </Field>
          </>
        ) : challenge ? (
          <>
            <Field label="کد تأیید">
              <input
                className="otp"
                aria-label="کد چهار رقمی"
                dir="ltr"
                inputMode="numeric"
                autoComplete="off"
                maxLength={4}
                pattern="[0-9]{4}"
                required
                value={otp}
                onChange={(e) =>
                  setOtp(ascii(e.target.value).replace(/\D/g, "").slice(0, 4))
                }
              />
            </Field>
            <div className="row spread">
              <button
                type="button"
                className="text-btn"
                onClick={() => {
                  setChallenge(null);
                  setOtp("");
                }}
              >
                تغییر شماره
              </button>
              <button
                type="button"
                className="text-btn"
                disabled={seconds > 0 || busy}
                onClick={() => void requestCode()}
              >
                {seconds > 0
                  ? `ارسال مجدد تا ${fa(seconds)} ثانیه`
                  : "ارسال مجدد"}
              </button>
            </div>
          </>
        ) : (
          <>
            <Field label="شماره موبایل">
              <input
                dir="ltr"
                type="tel"
                inputMode="tel"
                autoComplete="tel"
                placeholder="09xxxxxxxxx"
                value={phone}
                onChange={(e) => setPhone(ascii(e.target.value))}
                required
              />
            </Field>
            {register && (
              <Field label="نام و نام خانوادگی">
                <input
                  required
                  minLength={2}
                  maxLength={120}
                  value={name}
                  onChange={(e) => setName(e.target.value)}
                />
              </Field>
            )}
          </>
        )}
        {error !== null && <ErrorBox error={error} />}
        <Button
          type="submit"
          busy={busy}
          disabled={
            role === "admin"
              ? !username || !password
              : challenge
                ? otp.length !== 4
                : !validMobile(phone) || (register && name.trim().length < 2)
          }
        >
          {challenge
            ? "تأیید و ورود"
            : role === "admin"
              ? "ورود به پنل"
              : "دریافت کد ورود"}
        </Button>
        {role !== "admin" && !challenge && (
          <button
            className="text-btn"
            type="button"
            onClick={() => setRegister(!register)}
          >
            {register ? "قبلاً حساب دارید؟ ورود" : "حساب ندارید؟ ثبت‌نام"}
          </button>
        )}
      </form>
    </main>
  );
}
