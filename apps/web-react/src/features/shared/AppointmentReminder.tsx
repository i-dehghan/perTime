import { useState } from "react";
import { operations } from "../../lib/api";
import { useApi, useWrite } from "../../lib/query";
import { fa } from "../../lib/locale";
import { Button, ErrorBox, Field, QueryState } from "./ui";

type Preference = {
  enabled: boolean;
  amount: number;
  unit: "hours" | "days";
  smsEnabled: boolean;
  pushEnabled: boolean;
};
type PushConfiguration = { enabled: boolean; publicKey: string | null };
const bytes = (value: string) =>
  Uint8Array.from(
    atob(
      value
        .replace(/-/g, "+")
        .replace(/_/g, "/")
        .padEnd(Math.ceil(value.length / 4) * 4, "="),
    ),
    (c) => c.charCodeAt(0),
  );
function Editor({ path, value }: { path: string; value: Preference }) {
  const [form, setForm] = useState(value),
    [error, setError] = useState(""),
    [busy, setBusy] = useState(false),
    [saved, setSaved] = useState(false);
  const config = useApi<PushConfiguration>(
    "customer",
    "customer/push/configuration",
  );
  const write = useWrite("customer");
  const update = (patch: Partial<Preference>) => {
    setForm((v) => ({ ...v, ...patch }));
    setSaved(false);
  };
  async function connect() {
    setError("");
    setBusy(true);
    try {
      if (
        !config.data?.enabled ||
        !config.data.publicKey ||
        !("serviceWorker" in navigator) ||
        !("PushManager" in window) ||
        !("Notification" in window)
      )
        throw Error("دریافت اعلان گوشی در این محیط در دسترس نیست.");
      if ((await Notification.requestPermission()) !== "granted")
        throw Error("اجازه اعلان در مرورگر داده نشد.");
      const registration = await navigator.serviceWorker.ready;
      const subscription =
        (await registration.pushManager.getSubscription()) ??
        (await registration.pushManager.subscribe({
          userVisibleOnly: true,
          applicationServerKey: bytes(config.data.publicKey),
        }));
      const keys = subscription.toJSON().keys;
      if (!keys?.p256dh || !keys.auth) throw Error("ثبت دستگاه ناموفق بود.");
      await operations.post("customer", "customer/push/subscribe", {
        endpoint: subscription.endpoint,
        publicKey: keys.p256dh,
        authSecret: keys.auth,
      });
      update({ pushEnabled: true });
    } catch {
      setError(
        "ثبت اعلان گوشی ناموفق بود. تنظیمات مرورگر و سرویس اعلان را بررسی کنید.",
      );
    } finally {
      setBusy(false);
    }
  }
  return (
    <form
      className="form-stack appointment-reminder"
      onSubmit={(e) => {
        e.preventDefault();
        write.mutate({ path, body: form }, { onSuccess: () => setSaved(true) });
      }}
    >
      <label className="row">
        <input
          type="checkbox"
          checked={form.enabled}
          onChange={(e) =>
            update(
              e.target.checked
                ? { enabled: true }
                : { enabled: false, smsEnabled: false, pushEnabled: false },
            )
          }
        />{" "}
        یادآوری داخل برنامه
      </label>
      {form.enabled && (
        <>
          <Field label="چه مدت پیش از نوبت؟">
            <select
              value={form.unit}
              onChange={(e) =>
                update({
                  unit: e.target.value as Preference["unit"],
                  amount: Math.min(
                    form.amount,
                    e.target.value === "days" ? 30 : 720,
                  ),
                })
              }
            >
              <option value="days">روز</option>
              <option value="hours">ساعت</option>
            </select>
          </Field>
          <Field label="مدت یادآوری">
            <select
              value={form.amount}
              onChange={(e) => update({ amount: Number(e.target.value) })}
            >
              {Array.from(
                { length: form.unit === "days" ? 30 : 720 },
                (_, i) => (
                  <option key={i + 1} value={i + 1}>
                    {fa(i + 1)}
                  </option>
                ),
              )}
            </select>
          </Field>
          <label className="row">
            <input
              type="checkbox"
              checked={form.smsEnabled}
              onChange={(e) => update({ smsEnabled: e.target.checked })}
            />{" "}
            پیامک (پس از فعال‌سازی سرویس)
          </label>
          <label className="row">
            <input
              type="checkbox"
              checked={form.pushEnabled}
              disabled={(!form.pushEnabled && !config.data?.enabled) || busy}
              onChange={(e) =>
                e.target.checked
                  ? void connect()
                  : update({ pushEnabled: false })
              }
            />{" "}
            اعلان گوشی
          </label>
          {!config.data?.enabled && (
            <small className="muted">
              اعلان گوشی هنوز در این محیط فعال نیست.
            </small>
          )}
        </>
      )}
      <Button type="submit" busy={write.isPending || busy}>
        ذخیره یادآوری
      </Button>
      {saved && (
        <p className="success" role="status">
          تنظیمات یادآوری ذخیره شد.
        </p>
      )}
      {error && <p role="alert">{error}</p>}
      {write.isError && <ErrorBox error={write.error} />}
    </form>
  );
}
export function AppointmentReminder({ path }: { path: string }) {
  const [open, setOpen] = useState(false);
  const query = useApi<Preference>("customer", path, open);
  return (
    <section className="appointment-reminder">
      <button
        className="secondary"
        type="button"
        aria-expanded={open}
        onClick={() => setOpen(!open)}
      >
        {open ? "بستن تنظیمات یادآوری" : "تنظیم یادآوری نوبت"}
      </button>
      {open && (
        <QueryState query={query}>
          {(value) => <Editor path={path} value={value} />}
        </QueryState>
      )}
    </section>
  );
}
