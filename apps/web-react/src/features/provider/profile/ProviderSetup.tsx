import { useEffect, useRef, useState, type FormEvent } from "react";
import { Camera, Pencil, Trash2 } from "lucide-react";
import { Link, useLocation, useSearchParams } from "react-router-dom";
import { useQueryClient } from "@tanstack/react-query";
import {
  id,
  operations,
  uploadBusinessPhoto,
  removeBusinessPhoto,
  type Business,
  type Category,
} from "../../../lib/api";
import { useApi } from "../../../lib/query";
import { Button, ErrorBox, Field, Heading, QueryState } from "../../shared/ui";
import { LocationPicker } from "./LocationPicker";
import { storedBusinessPoint, type GeoPoint } from "./map-model";
import "./profile.css";

interface ProfileBusiness extends Business {
  latitude?: number | null;
  longitude?: number | null;
}
const businessQuery = ["provider", "/provider/businesses"];

export function ProviderSetup() {
  const [params] = useSearchParams();
  const editRoute = useLocation().pathname === "/provider/edit";
  const requestedId = params.get("businessId") || "";
  const [business, setBusiness] = useState(requestedId);
  const [created, setCreated] = useState("");
  const [notice, setNotice] = useState("");
  const [busy, setBusy] = useState(false);
  const rows = useApi<ProfileBusiness[]>("provider", "/provider/businesses");
  const qc = useQueryClient();
  const [autoSelect, setAutoSelect] = useState(true);
  const lastRequested = useRef(requestedId);
  const mounted = useRef(false);
  useEffect(() => {
    mounted.current = true;
    return () => {
      mounted.current = false;
    };
  }, []);
  useEffect(() => {
    if (busy) return;
    if (lastRequested.current !== requestedId) {
      lastRequested.current = requestedId;
      setBusiness(requestedId);
      setCreated("");
      setNotice("");
      setAutoSelect(true);
      return;
    }
    if (autoSelect && editRoute && rows.data) {
      if (!business && rows.data.length === 1)
        setBusiness(String(rows.data[0].id));
      setAutoSelect(false);
    }
  }, [business, editRoute, rows.data, requestedId, autoSelect, busy]);
  const clearNotice = () => setNotice("");
  async function saved(result: ProfileBusiness, isNew: boolean) {
    if (!mounted.current) return;
    qc.setQueryData<ProfileBusiness[]>(businessQuery, (previous) => {
      const existing = (previous || []).find((b) => String(b.id) === result.id);
      return existing
        ? (previous || []).map((b) =>
            String(b.id) === result.id ? { ...b, ...result } : b,
          )
        : [...(previous || []), result];
    });
    if (isNew) {
      setCreated(result.id);
      setBusiness(result.id);
    }
    setNotice("اطلاعات کسب‌وکار ذخیره شد.");
    await qc.invalidateQueries({ queryKey: businessQuery });
    await qc.invalidateQueries({ queryKey: ["customer"] });
  }
  return (
    <section className="provider-profile-editor">
      <Heading
        title={editRoute ? "ویرایش اطلاعات کسب‌وکار" : "ثبت و اطلاعات کسب‌وکار"}
        back="/provider/profile"
        description="مشخصات و موقعیت محل کار خود را ثبت کنید."
      />
      <QueryState query={rows}>
        {(items) => {
          const selected = items.find((row) => String(row.id) === business);
          return (
            <>
              <Field label="انتخاب کسب‌وکار">
                <select
                  value={selected ? business : ""}
                  disabled={busy}
                  onChange={(event) => {
                    setAutoSelect(false);
                    setBusiness(event.target.value);
                    setCreated("");
                    setNotice("");
                  }}
                >
                  <option value="">ثبت کسب‌وکار جدید</option>
                  {items.map((row) => (
                    <option key={row.id} value={row.id}>
                      {row.name}
                    </option>
                  ))}
                </select>
              </Field>
              {business && !selected ? (
                <ErrorBox
                  error={
                    new Error("کسب‌وکار انتخاب‌شده در دسترس حساب شما نیست.")
                  }
                />
              ) : (
                <ProfileForm
                  key={selected?.id || "new"}
                  initial={selected}
                  busy={busy}
                  setBusy={setBusy}
                  onSaved={saved}
                  onEdit={clearNotice}
                />
              )}
            </>
          );
        }}
      </QueryState>
      {notice && (
        <section className="card form-stack">
          <p role="status" className="success">
            {notice}
          </p>
          {!editRoute && created && created === business && (
            <Link
              className="primary"
              to={`/provider/category?businessId=${id(created)}`}
            >
              انتخاب دسته‌بندی و خدمات
            </Link>
          )}
        </section>
      )}
    </section>
  );
}

function ProfileForm({
  initial,
  busy,
  setBusy,
  onSaved,
  onEdit,
}: {
  initial?: ProfileBusiness;
  busy: boolean;
  setBusy: (busy: boolean) => void;
  onSaved: (result: ProfileBusiness, isNew: boolean) => Promise<void>;
  onEdit: () => void;
}) {
  const [name, setName] = useState(initial?.name || ""),
    [category, setCategory] = useState(initial?.categoryId || ""),
    [province, setProvince] = useState(initial?.province || ""),
    [city, setCity] = useState(initial?.city || ""),
    [address, setAddress] = useState(initial?.address || "");
  const [point, setPoint] = useState<GeoPoint | null>(() =>
    storedBusinessPoint(initial?.latitude, initial?.longitude),
  );
  const [pointChanged, setPointChanged] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const request = useRef<{ payload: string; key: string } | null>(null);
  const categories = useApi<Category[]>("provider", "/provider/categories");
  async function save(event: FormEvent) {
    event.preventDefault();
    if (busy) return;
    setBusy(true);
    setError(null);
    onEdit();
    const profile = {
      id: initial?.id || null,
      name: name.trim(),
      categoryId: category,
      province: province.trim(),
      city: city.trim(),
      address: address.trim(),
      ...(!initial || pointChanged || point
        ? { latitude: point?.lat ?? null, longitude: point?.lng ?? null }
        : {}),
    };
    const payload = JSON.stringify(profile);
    // Retry an uncertain create with the same idempotency key and exact payload.
    if (!request.current || request.current.payload !== payload)
      request.current = { payload, key: crypto.randomUUID() };
    try {
      const result = await operations.post<{ id: string }>(
        "provider",
        "/provider/businesses/profile",
        { ...profile, requestId: request.current.key },
      );
      await onSaved(
        {
          ...initial,
          ...profile,
          id: result.id,
          hasPhoto: !!initial?.hasPhoto,
        },
        !initial,
      );
    } catch (failure) {
      setError(failure);
    } finally {
      setBusy(false);
    }
  }
  return (
    <>
      <BusinessPhotoEditor
        business={initial?.id}
        name={name}
        hasPhoto={!!initial?.hasPhoto}
        busy={busy}
        setBusy={setBusy}
      />
      <form className="card form-stack business-profile-form" onSubmit={save}>
        {(
          [
            ["نام کسب‌وکار", name, setName, 150, true],
            ["استان", province, setProvince, 80, true],
            ["شهر", city, setCity, 80, true],
            ["آدرس", address, setAddress, 500, false],
          ] as const
        ).map(([label, value, setter, maxLength, required]) => (
          <Field key={label} label={label}>
            {label === "آدرس" ? (
              <textarea
                maxLength={maxLength}
                value={value}
                rows={2}
                disabled={busy}
                onChange={(event) => {
                  setter(event.target.value);
                  onEdit();
                }}
              />
            ) : (
              <input
                maxLength={maxLength}
                value={value}
                required={required}
                disabled={busy}
                onChange={(event) => {
                  setter(event.target.value);
                  onEdit();
                }}
              />
            )}
          </Field>
        ))}
        {initial ? (
          <div className="form-stack">
            <span>
              فعالیت فعلی: <strong>{initial.categoryName}</strong>
            </span>
            <Link
              className="secondary"
              to={`/provider/category?businessId=${id(initial.id)}`}
            >
              تغییر نوع فعالیت
            </Link>
          </div>
        ) : (
          <QueryState query={categories}>
            {(items) => (
              <Field label="دسته‌بندی کسب‌وکار">
                <select
                  required
                  value={category}
                  disabled={busy}
                  onChange={(event) => {
                    setCategory(event.target.value);
                    onEdit();
                  }}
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
        )}
        <h2>موقعیت محل کار</h2>
        <LocationPicker
          value={point}
          disabled={busy}
          onChange={(value) => {
            setPoint(value);
            setPointChanged(true);
            onEdit();
          }}
        />
        {error !== null && <ErrorBox error={error} />}
        <div className="business-profile-actions">
          <Button
            type="submit"
            busy={busy}
            disabled={
              !category || !name.trim() || !province.trim() || !city.trim()
            }
          >
            ذخیره اطلاعات
          </Button>
          <Link className="secondary" to="/provider/profile">
            بازگشت
          </Link>
        </div>
      </form>
    </>
  );
}

function BusinessPhotoEditor({
  business,
  name,
  hasPhoto,
  busy,
  setBusy,
}: {
  business?: string;
  name: string;
  hasPhoto: boolean;
  busy: boolean;
  setBusy: (busy: boolean) => void;
}) {
  const [menu, setMenu] = useState<"actions" | "confirm" | null>(null);
  const [version, setVersion] = useState(0);
  const [unavailable, setUnavailable] = useState(false);
  const [notice, setNotice] = useState("");
  const [error, setError] = useState<unknown>(null);
  const input = useRef<HTMLInputElement>(null);
  const dialog = useRef<HTMLDialogElement>(null);
  const trigger = useRef<HTMLButtonElement>(null);
  const qc = useQueryClient();
  useEffect(() => {
    if (menu && !dialog.current?.open) dialog.current?.showModal();
    if (!menu && dialog.current?.open) dialog.current.close();
  }, [menu]);
  useEffect(() => {
    setUnavailable(false);
  }, [version, hasPhoto]);
  function closeMenu() {
    dialog.current?.close();
    setMenu(null);
    trigger.current?.focus();
  }
  function chooseFile() {
    if (!business || busy || !input.current) return;
    closeMenu();
    input.current.value = "";
    input.current.click();
  }
  async function mutate(file: File | null) {
    if (!business || busy) return;
    closeMenu();
    setBusy(true);
    setError(null);
    setNotice("");
    try {
      if (file) await uploadBusinessPhoto(business, file);
      else await removeBusinessPhoto(business);
      qc.setQueryData<ProfileBusiness[]>(businessQuery, (rows) =>
        rows?.map((row) =>
          String(row.id) === business ? { ...row, hasPhoto: !!file } : row,
        ),
      );
      setVersion((current) => current + 1);
      setNotice(file ? "عکس کسب‌وکار ذخیره شد." : "تصویر کسب‌وکار حذف شد.");
      await qc.invalidateQueries({ queryKey: businessQuery });
      await qc.invalidateQueries({ queryKey: ["customer"] });
    } catch (failure) {
      setError(failure);
    } finally {
      setBusy(false);
    }
  }
  return (
    <section className="business-photo-editor" aria-label="تصویر کسب‌وکار">
      <button
        className="business-photo-trigger"
        type="button"
        aria-haspopup="dialog"
        aria-label="مدیریت تصویر کسب‌وکار"
        disabled={!business || busy}
        ref={trigger}
        onClick={() => setMenu("actions")}
      >
        {hasPhoto && !unavailable ? (
          <img
            src={`/api/v1/operations/provider/businesses/${id(business)}/photo?v=${version}`}
            alt="تصویر کسب‌وکار"
            onError={() => setUnavailable(true)}
          />
        ) : (
          <Camera size={37} strokeWidth={1.6} aria-hidden="true" />
        )}
        <span className="business-photo-badge" aria-hidden="true">
          <Pencil size={14} />
        </span>
      </button>
      <strong className="business-photo-name">
        {name.trim() || "کسب‌وکار شما"}
      </strong>
      <p className="muted">
        {business
          ? "برای تغییر تصویر، روی آن بزنید."
          : "پس از ذخیره مشخصات، تصویر خود را انتخاب کنید."}
      </p>
      {notice && (
        <p className="success" role="status">
          {notice}
        </p>
      )}
      {error !== null && <ErrorBox error={error} />}
      <input
        hidden
        ref={input}
        type="file"
        aria-label="انتخاب تصویر کسب‌وکار"
        accept="image/jpeg,image/png,image/webp"
        disabled={!business || busy}
        onChange={(event) => {
          const file = event.target.files?.[0];
          event.target.value = "";
          if (file) void mutate(file);
        }}
      />
      <dialog
        className="business-photo-sheet"
        ref={dialog}
        aria-labelledby="business-photo-dialog-title"
        onCancel={(event) => {
          event.preventDefault();
          closeMenu();
        }}
        onClick={(event) => {
          if (event.target === event.currentTarget) closeMenu();
        }}
      >
        <h2 id="business-photo-dialog-title">تصویر کسب‌وکار</h2>
        {menu === "confirm" ? (
          <>
            <p>تصویر فعلی کسب‌وکار حذف شود؟</p>
            <Button
              type="button"
              className="danger"
              onClick={() => void mutate(null)}
            >
              <Trash2 size={18} />
              تأیید حذف تصویر
            </Button>
          </>
        ) : (
          <>
            <Button type="button" onClick={chooseFile}>
              <Pencil size={18} />
              {hasPhoto ? "ویرایش تصویر" : "انتخاب تصویر"}
            </Button>
            {hasPhoto && (
              <Button
                type="button"
                className="danger"
                onClick={() => setMenu("confirm")}
              >
                <Trash2 size={18} />
                حذف تصویر
              </Button>
            )}
            <p className="muted">
              JPEG، PNG یا WebP تا ۴ مگابایت. تصویر فقط برای مشتریان دارای
              ارتباط تأییدشده نمایش داده می‌شود.
            </p>
          </>
        )}
        <Button type="button" className="secondary" onClick={closeMenu}>
          انصراف
        </Button>
      </dialog>
    </section>
  );
}
