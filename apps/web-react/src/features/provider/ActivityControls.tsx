import { useEffect, useRef, useState, type ReactNode } from "react";
import { ChevronDown, ChevronLeft, Check, Tags, Grid2X2 } from "lucide-react";
import { Link, useSearchParams } from "react-router-dom";
import { useApi, useWrite } from "../../lib/query";
import { id, type Business, type Category, type Service } from "../../lib/api";
import { fa } from "../../lib/locale";
import {
  Button,
  Empty,
  ErrorBox,
  Heading,
  QueryState,
  SelectBusiness,
} from "../shared/ui";
import "./activity-controls.css";

/** A native modal provides focus trapping, keyboard cancellation and focus restoration. */
export function ProviderSheet({
  title,
  children,
  onClose,
  busy = false,
}: {
  title: string;
  children: ReactNode;
  onClose: () => void;
  busy?: boolean;
}) {
  const dialog = useRef<HTMLDialogElement>(null);
  useEffect(() => {
    const el = dialog.current;
    if (el && !el.open) el.showModal();
    return () => {
      if (el?.open) el.close();
    };
  }, []);
  return (
    <dialog
      ref={dialog}
      className="provider-action-sheet"
      aria-label={title}
      onCancel={(event) => {
        event.preventDefault();
        if (!busy) onClose();
      }}
    >
      <header className="provider-sheet-header">
        <h2>{title}</h2>
        <button
          type="button"
          className="secondary"
          disabled={busy}
          onClick={onClose}
        >
          بستن
        </button>
      </header>
      {children}
    </dialog>
  );
}

/** Single clickable field. Numeric options are scrollable only when the sheet opens. */
export function ScrollNumber({
  label,
  value,
  options,
  onChange,
  display = (v) => fa(v),
  disabled = false,
}: {
  label: string;
  value: number;
  options: number[];
  onChange: (v: number) => void;
  display?: (v: number) => string;
  disabled?: boolean;
}) {
  const [open, setOpen] = useState(false),
    [draft, setDraft] = useState(value);
  const picker = useRef<HTMLSelectElement>(null);
  useEffect(() => {
    if (open) picker.current?.focus();
  }, [open]);
  return (
    <div className="provider-scroll-field">
      <span>{label}</span>
      <button
        type="button"
        className="provider-scroll-trigger"
        aria-label={label}
        aria-haspopup="dialog"
        disabled={disabled}
        onClick={() => {
          setDraft(value);
          setOpen(true);
        }}
      >
        <strong>{display(value)}</strong>
        <ChevronDown size={18} />
      </button>
      {open && (
        <ProviderSheet title={label} onClose={() => setOpen(false)}>
          <p className="muted">مقدار را با حرکت در فهرست انتخاب کنید.</p>
          <select
            ref={picker}
            className="provider-scroll-list"
            size={7}
            aria-label={`${label} - انتخاب`}
            value={draft}
            onChange={(e) => setDraft(Number(e.target.value))}
          >
            {options.map((n) => (
              <option key={n} value={n}>
                {display(n)}
              </option>
            ))}
          </select>
          <div className="provider-sheet-actions">
            <button
              className="secondary"
              type="button"
              onClick={() => setOpen(false)}
            >
              انصراف
            </button>
            <Button
              type="button"
              onClick={() => {
                onChange(draft);
                setOpen(false);
              }}
            >
              تأیید انتخاب
            </Button>
          </div>
        </ProviderSheet>
      )}
    </div>
  );
}
export const numericOptions = (min: number, max: number) =>
  Array.from({ length: max - min + 1 }, (_, i) => min + i);
export function ProviderCategory() {
  const [params] = useSearchParams(),
    [business, setBusiness] = useState(params.get("businessId") || ""),
    [draft, setDraft] = useState<Category | null>(null),
    [filter, setFilter] = useState(""),
    [notice, setNotice] = useState("");
  const categories = useApi<Category[]>("provider", "/provider/categories"),
    businesses = useApi<Business[]>("provider", "/provider/businesses"),
    base = `/provider/businesses/${id(business)}`;
  const catalog = useApi<Service[]>(
      "provider",
      base + "/service-catalog",
      !!business,
    ),
    write = useWrite("provider");
  const current = businesses.data?.find((b) => String(b.id) === business),
    currentId = String(current?.categoryId ?? ""),
    rows = catalog.data ?? [];
  const previous = rows.filter(
      (s) => String(s.categoryId) !== String(draft?.id),
    ),
    conflicts = previous.filter((s) => s.isActive);
  function toggle(service: Service) {
    setNotice("");
    write.mutate(
      {
        path: base + `/services/${id(service.id)}/active`,
        body: { isActive: !service.isActive },
      },
      { onSuccess: () => setNotice("وضعیت خدمت ذخیره شد.") },
    );
  }
  return (
    <>
      <Heading
        title="تنظیمات دسته‌بندی"
        description="نوع فعالیت فعلی و خدمات کسب‌وکار"
        back="/provider"
      />
      <SelectBusiness
        role="provider"
        value={business}
        onChange={(v) => {
          setBusiness(v);
          setDraft(null);
          setFilter("");
          setNotice("");
          write.reset();
        }}
      />
      {current && (
        <section className="provider-activity-hero">
          <Grid2X2 size={26} />
          <div>
            <small>نوع فعالیت</small>
            <h2>{current.categoryName || "انتخاب نشده"}</h2>
            <span>دسته‌بندی فعال کسب‌وکار</span>
          </div>
          <b>فعال</b>
        </section>
      )}
      <section className="card provider-activity-surface">
        <div className="row spread">
          <div>
            <h2>دسته‌بندی‌ها</h2>
            <p className="muted">
              برای تغییر فعالیت، دسته موردنظر را انتخاب کنید.
            </p>
          </div>
          <span className="provider-count">
            {fa(categories.data?.length ?? 0)}
          </span>
        </div>
        <input
          type="search"
          aria-label="جستجوی دسته‌بندی"
          placeholder="جستجوی دسته‌بندی"
          value={filter}
          onChange={(e) => setFilter(e.target.value)}
        />
        <QueryState query={categories}>
          {(values) => {
            const visible = values.filter((c) =>
              c.name.includes(filter.trim()),
            );
            return visible.length ? (
              <div className="provider-category-grid">
                {visible.map((c) => {
                  const selected = String(c.id) === currentId;
                  return (
                    <button
                      className={`provider-category-card${selected ? " current" : ""}`}
                      key={c.id}
                      type="button"
                      aria-pressed={selected}
                      aria-label={`${c.name} ${selected ? "انتخاب فعلی" : "انتخاب فعالیت"}`}
                      disabled={!current || write.isPending}
                      onClick={() => {
                        if (!selected) {
                          setDraft(c);
                          setNotice("");
                          write.reset();
                        }
                      }}
                    >
                      <span className="provider-category-top">
                        <Tags size={22} />
                        <span className="provider-category-radio">
                          {selected && <Check size={16} />}
                        </span>
                      </span>
                      <strong>{c.name}</strong>
                      <small>
                        {selected ? "انتخاب فعلی" : "انتخاب فعالیت"}
                      </small>
                    </button>
                  );
                })}
              </div>
            ) : (
              <Empty>دسته‌بندی مطابق جستجو یافت نشد.</Empty>
            );
          }}
        </QueryState>
      </section>
      {current && (
        <Link
          className="primary provider-category-link"
          to={`/provider/services?businessId=${id(business)}&from=category`}
        >
          مدیریت خدمات <ChevronLeft size={18} />
        </Link>
      )}
      {notice && !draft && (
        <p role="status" className="success">
          {notice}
        </p>
      )}
      {draft && current && (
        <ProviderSheet
          title="تغییر فعالیت کسب‌وکار"
          busy={write.isPending}
          onClose={() => {
            setDraft(null);
            setNotice("");
            write.reset();
          }}
        >
          <section className="provider-category-summary">
            <div>
              <small>فعالیت فعلی</small>
              <strong>{current.categoryName}</strong>
            </div>
            <ChevronLeft size={20} />
            <div>
              <small>فعالیت جدید</small>
              <strong>{draft.name}</strong>
            </div>
          </section>
          <QueryState query={catalog}>
            {() =>
              previous.length ? (
                <section className="provider-activity-conflicts">
                  <h3>وضعیت خدمات دسته قبلی</h3>
                  <p>
                    برای تغییر دسته، خدمات فعال دسته قبلی را غیرفعال کنید. هر
                    تغییر همان لحظه ذخیره می‌شود؛ نوبت‌های ثبت‌شده و سابقه
                    مراجعه حذف نمی‌شوند.
                  </p>
                  {previous.map((s) => (
                    <article key={s.id} className="provider-conflict-row">
                      <div>
                        <strong>{s.name}</strong>
                        <small>{s.isActive ? "فعال" : "غیرفعال"}</small>
                      </div>
                      <Button
                        className={s.isActive ? "danger" : "secondary"}
                        disabled={
                          !s.isActive && String(s.categoryId) !== currentId
                        }
                        busy={write.isPending}
                        onClick={() => toggle(s)}
                      >
                        {s.isActive ? "غیرفعال‌سازی" : "فعال‌سازی"}
                      </Button>
                    </article>
                  ))}
                </section>
              ) : (
                <p className="muted">
                  با ثبت فعالیت جدید، سوابق قبلی بدون تغییر می‌مانند.
                </p>
              )
            }
          </QueryState>
          {write.isError && <ErrorBox error={write.error} />}
          {notice && (
            <p role="status" className="success">
              {notice}
            </p>
          )}
          <div className="provider-sheet-actions">
            <button
              type="button"
              className="secondary"
              disabled={write.isPending}
              onClick={() => {
                setDraft(null);
                setNotice("");
                write.reset();
              }}
            >
              انصراف
            </button>
            <Button
              type="button"
              disabled={
                !catalog.isSuccess || catalog.isFetching || conflicts.length > 0
              }
              busy={write.isPending}
              onClick={() =>
                write.mutate(
                  { path: base + "/category", body: { categoryId: draft.id } },
                  {
                    onSuccess: () => {
                      setDraft(null);
                      setNotice("دسته‌بندی کسب‌وکار ذخیره شد.");
                    },
                  },
                )
              }
            >
              ذخیره دسته‌بندی
            </Button>
          </div>
        </ProviderSheet>
      )}
    </>
  );
}
