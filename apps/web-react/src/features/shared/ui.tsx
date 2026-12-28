import {
  cloneElement,
  isValidElement,
  useId,
  useEffect,
  useState,
  type ReactElement,
  type ReactNode,
} from "react";
import {
  AlertCircle,
  ChevronDown,
  ChevronLeft,
  Inbox,
  LoaderCircle,
  Search,
  Store,
  UserRound,
} from "lucide-react";
import { Link } from "react-router-dom";
import { useApi } from "../../lib/query";
import { type Business, type Role } from "../../lib/api";
import { fa, gregorian, monthDays, persianDate, today } from "../../lib/locale";
export const ErrorBox = ({
  error,
  retry,
}: {
  error: unknown;
  retry?: () => void;
}) => (
  <div className="error" role="alert">
    <AlertCircle size={20} />
    <span>
      {error instanceof Error ? error.message : "دریافت اطلاعات ناموفق بود."}
    </span>
    {retry && (
      <button className="secondary small" onClick={retry}>
        تلاش مجدد
      </button>
    )}
  </div>
);
export const Empty = ({
  children = "موردی برای نمایش وجود ندارد.",
}: {
  children?: ReactNode;
}) => (
  <div className="empty">
    <Inbox size={32} />
    <p>{children}</p>
  </div>
);
export const Loading = ({ count = 3 }: { count?: number }) => (
  <div className="skeletons" role="status" aria-label="در حال دریافت اطلاعات">
    {Array.from({ length: count }, (_, i) => (
      <div className="skeleton" key={i} />
    ))}
  </div>
);
export function QueryState<T>({
  query,
  children,
}: {
  query: {
    isPending: boolean;
    isError: boolean;
    error: unknown;
    data: T | undefined;
    refetch: () => unknown;
  };
  children: (data: T) => ReactNode;
}) {
  return query.isPending ? (
    <Loading />
  ) : query.isError ? (
    <ErrorBox error={query.error} retry={() => void query.refetch()} />
  ) : query.data !== undefined ? (
    <>{children(query.data)}</>
  ) : (
    <Empty />
  );
}
export function Heading({
  title,
  description,
  back,
}: {
  title: string;
  description?: string;
  back?: string;
}) {
  return (
    <div className="page-heading">
      {back && (
        <Link className="icon-btn" to={back} aria-label="بازگشت">
          <ChevronLeft />
        </Link>
      )}
      <div>
        <h1>{title}</h1>
        {description && <p className="muted">{description}</p>}
      </div>
    </div>
  );
}
export const SearchField = ({
  value,
  onChange,
  placeholder = "جستجو",
}: {
  value: string;
  onChange: (v: string) => void;
  placeholder?: string;
}) => (
  <label className="search">
    <Search size={20} />
    <input
      aria-label={placeholder}
      placeholder={placeholder}
      value={value}
      onChange={(e) => onChange(e.target.value)}
    />
  </label>
);
export const Button = ({
  children,
  busy = false,
  ...props
}: React.ButtonHTMLAttributes<HTMLButtonElement> & { busy?: boolean }) => (
  <button
    {...props}
    disabled={props.disabled || busy}
    className={props.className || "primary"}
  >
    {busy && <LoaderCircle className="spin" size={17} />} {children}
  </button>
);
export function Field({
  label,
  children,
}: {
  label: string;
  children: ReactNode;
}) {
  const labelId = useId();
  const direct =
    isValidElement(children) &&
    typeof children.type === "string" &&
    ["input", "select", "textarea"].includes(children.type);
  if (!direct)
    return (
      <div className="field" role="group" aria-labelledby={labelId}>
        <span id={labelId}>{label}</span>
        {children}
      </div>
    );
  const control = cloneElement(
    children as ReactElement<{
      "aria-labelledby"?: string;
      "aria-label"?: string;
    }>,
    (children.props as { "aria-label"?: string })["aria-label"]
      ? {}
      : { "aria-labelledby": labelId },
  );
  return (
    <label className="field">
      <span id={labelId}>{label}</span>
      {control}
    </label>
  );
}
export function SelectBusiness({
  role,
  value,
  onChange,
}: {
  role: "provider" | "customer";
  value: string;
  onChange: (v: string) => void;
}) {
  const query = useApi<Business[]>(role, `/${role}/businesses`);
  useEffect(() => {
    if (query.data?.length === 1 && !value) onChange(String(query.data[0].id));
  }, [query.data, value, onChange]);
  return (
    <QueryState query={query}>
      {(rows) =>
        rows.length ? (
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
        ) : (
          <Empty>
            {role === "provider" ? (
              <Link to="/provider/setup">ثبت کسب‌وکار جدید</Link>
            ) : (
              "ابتدا باید عضو یک کسب‌وکار شوید."
            )}
          </Empty>
        )
      }
    </QueryState>
  );
}
export const Badge = ({
  children,
  tone = "neutral",
}: {
  children: ReactNode;
  tone?: "neutral" | "good" | "bad" | "warn";
}) => <span className={"badge " + tone}>{children}</span>;
export const Avatar = ({
  name,
  kind = "user",
}: {
  name?: string;
  kind?: "user" | "business";
}) => (
  <div className="avatar" aria-hidden>
    {name?.trim().slice(0, 1) ||
      (kind === "business" ? <Store /> : <UserRound />)}
  </div>
);
export function NavRow({
  to,
  label,
  icon,
}: {
  to: string;
  label: string;
  icon: ReactNode;
}) {
  return (
    <Link className="nav-row" to={to}>
      {icon}
      <span>{label}</span>
      <ChevronLeft size={17} />
    </Link>
  );
}
const months = [
  "فروردین",
  "اردیبهشت",
  "خرداد",
  "تیر",
  "مرداد",
  "شهریور",
  "مهر",
  "آبان",
  "آذر",
  "دی",
  "بهمن",
  "اسفند",
];
export function PersianDatePicker({
  value,
  onChange,
  min = today(),
  max,
  label = "تاریخ شمسی",
}: {
  value: string;
  onChange: (v: string) => void;
  min?: string;
  max?: string;
  label?: string;
}) {
  const minDate = persianDate(min);
  const chosen = persianDate(value || min);
  const [year, setYear] = useState(chosen.jy);
  const [month, setMonth] = useState(chosen.jm);
  const [day, setDay] = useState(chosen.jd);
  useEffect(() => {
    if (value) {
      const p = persianDate(value);
      setYear(p.jy);
      setMonth(p.jm);
      setDay(p.jd);
    }
  }, [value]);
  function choose(y: number, m: number, d: number) {
    const nd = Math.max(1, Math.min(d, monthDays(y, m)));
    setYear(y);
    setMonth(m);
    setDay(nd);
    const date = gregorian(y, m, nd);
    onChange(date < min ? min : max && date > max ? max : date);
  }
  return (
    <fieldset className="date-picker">
      <legend>{label}</legend>
      <div className="date-fields">
        <label>
          <span>روز</span>
          <select
            aria-label="روز"
            value={day}
            onChange={(e) => choose(year, month, +e.target.value)}
          >
            {Array.from({ length: monthDays(year, month) }, (_, i) => (
              <option
                key={i}
                disabled={
                  gregorian(year, month, i + 1) < min ||
                  (!!max && gregorian(year, month, i + 1) > max)
                }
                value={i + 1}
              >
                {fa(i + 1)}
              </option>
            ))}
          </select>
        </label>
        <label>
          <span>ماه</span>
          <select
            aria-label="ماه"
            value={month}
            onChange={(e) => choose(year, +e.target.value, day)}
          >
            {months.map((m, i) => (
              <option
                key={m}
                disabled={
                  gregorian(year, i + 1, monthDays(year, i + 1)) < min ||
                  (!!max && gregorian(year, i + 1, 1) > max)
                }
                value={i + 1}
              >
                {m}
              </option>
            ))}
          </select>
        </label>
        <label>
          <span>سال</span>
          <select
            aria-label="سال"
            value={year}
            onChange={(e) => choose(+e.target.value, month, day)}
          >
            {Array.from(
              { length: Math.max(3, year - minDate.jy + 3) },
              (_, i) => (
                <option
                  key={i}
                  disabled={!!max && gregorian(minDate.jy + i, 1, 1) > max}
                  value={minDate.jy + i}
                >
                  {fa(minDate.jy + i)}
                </option>
              ),
            )}
          </select>
        </label>
      </div>
    </fieldset>
  );
}
