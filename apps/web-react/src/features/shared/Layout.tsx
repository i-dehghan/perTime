import { useState, Suspense, type ReactNode } from "react";
import {
  NavLink,
  Link,
  Outlet,
  useNavigate,
  useLocation,
} from "react-router-dom";
import {
  Bell,
  Mail,
  Calendar,
  Users,
  Store,
  Home,
  UserRound,
  LogOut,
  Inbox,
  Settings,
  Layers,
  Ticket,
  Wallet,
  BarChart3,
  Menu,
  ChevronLeft,
  ScanLine,
  ClipboardList,
  Clock,
  HelpCircle,
  BookOpen,
} from "lucide-react";
import { Brand } from "../auth/Login";
import { useSession } from "../auth/Session";
import { useApi } from "../../lib/query";
import { fa } from "../../lib/locale";
import { Avatar, ErrorBox, NavRow, Button, Loading } from "./ui";
export const adminNav = [
  ["", "داشبورد", Home],
  ["users", "مشتریان", Users],
  ["businesses", "کسب‌وکارها", Store],
  ["categories", "دسته‌بندی‌ها", Layers],
  ["services", "خدمات", ClipboardList],
  ["fields", "فیلدهای اختصاصی", Settings],
  ["visits", "مراجعات", BookOpen],
  ["bookings", "نوبت‌ها", Calendar],
  ["notifications", "اعلان‌ها", Bell],
  ["settings", "تنظیمات یادآوری", Settings],
  ["subscriptions", "اشتراک و پلن‌ها", Ticket],
  ["wallets", "کیف پول پیامکی", Wallet],
  ["financial-report", "گزارش مالی و پیامک", BarChart3],
  ["support", "پشتیبانی", HelpCircle],
] as const;
export function Layout() {
  const { role, account, logout } = useSession(),
    navigate = useNavigate();
  const [error, setError] = useState<unknown>(null),
    [busy, setBusy] = useState(false),
    [menu, setMenu] = useState(false);
  const unread = useApi<{ count: number }>(
    role,
    `/${role}/notifications/unread-count`,
    role !== "admin",
  );
  const signOut = async () => {
    setBusy(true);
    try {
      await logout();
      navigate(`/login/${role}`, { replace: true });
    } catch (e) {
      setError(e);
      setBusy(false);
    }
  };
  if (role === "admin")
    return (
      <div className="admin-shell">
        <aside className={menu ? "open" : ""}>
          <Brand />
          <div className="admin-who">
            <Avatar name={account.displayName} />
            <div>
              <strong>{account.displayName || "مدیر"}</strong>
              <small>مدیریت پرتایم</small>
            </div>
          </div>
          <nav>
            {adminNav.map(([path, label, Icon]) => (
              <NavLink
                end={path === ""}
                onClick={() => setMenu(false)}
                key={path}
                to={"/admin" + (path ? "/" + path : "")}
              >
                <Icon size={19} />
                {label}
              </NavLink>
            ))}
          </nav>
          <Button className="logout" busy={busy} onClick={() => void signOut()}>
            <LogOut size={18} />
            خروج از حساب
          </Button>
        </aside>
        <div className="admin-main">
          <header>
            <button
              className="icon-btn menu-toggle"
              onClick={() => setMenu(!menu)}
              aria-label="منو"
            >
              <Menu />
            </button>
            <span>پنل مدیریت مرکزی</span>
            <Avatar name={account.displayName} />
          </header>
          {error !== null && <ErrorBox error={error} />}
          <main>
            <Suspense fallback={<Loading />}>
              <Outlet />
            </Suspense>
          </main>
        </div>
      </div>
    );
  const tabs =
    role === "customer"
      ? ([
          ["", "خانه", Home],
          ["businesses", "کسب‌وکارها", Store],
          ["appointments", "نوبت‌ها", Calendar],
          ["profile", "پروفایل", UserRound],
        ] as const)
      : ([
          ["", "مشتریان", Users],
          ["appointments", "درخواست‌ها", Calendar],
          ["relationships", "ارتباط‌ها", Inbox],
          ["profile", "پروفایل", UserRound],
        ] as const);
  return (
    <div className={`mobile-shell ${role}`}>
      <header className="mobile-header">
        <Link to={"/" + role}>
          <Brand />
        </Link>
        <NavLink
          to={`/${role}/notifications`}
          className="icon-btn notification"
          aria-label="اعلان‌ها"
        >
          <Mail size={22} />
          {(unread.data?.count ?? 0) > 0 && (
            <span className="unread">{fa(unread.data!.count)}</span>
          )}
        </NavLink>
      </header>
      <main className="mobile-content">
        <FirstTimeGuide key={role} role={role} />
        <Suspense fallback={<Loading />}>
          <Outlet />
        </Suspense>
      </main>
      <nav className="bottom-nav" aria-label="منوی اصلی">
        {tabs.map(([path, label, Icon]) => (
          <NavLink
            key={path}
            end={!path}
            to={`/${role}${path ? "/" + path : ""}`}
          >
            <Icon size={22} strokeWidth={1.7} />
            <span>{label}</span>
          </NavLink>
        ))}
      </nav>
    </div>
  );
}
export function Profile() {
  const { role, account, logout } = useSession();
  const navigate = useNavigate();
  const [busy, setBusy] = useState(false),
    [error, setError] = useState<unknown>(null);
  const entries =
    role === "customer"
      ? ([
          ["appointments", "درخواست‌ها و نوبت‌های من", Calendar],
          ["businesses", "کسب‌وکارهای من", Store],
          ["relationships", "درخواست‌های ارتباط و رضایت", Users],
          ["check-in", "کد پذیرش من", ScanLine],
          ["notifications", "اعلان‌ها و تنظیمات یادآوری", Bell],
          ["support", "پشتیبانی پرتایم", HelpCircle],
          ["guide", "راهنمای استفاده", BookOpen],
        ] as const)
      : ([
          ["setup", "ثبت و اطلاعات کسب‌وکار", Store],
          ["category", "تنظیمات دسته‌بندی", Layers],
          ["services", "مدیریت خدمات", ClipboardList],
          ["schedule", "تنظیمات ساعت کاری", Clock],
          ["visit", "ثبت مراجعه", BookOpen],
          ["relationships", "دعوت و درخواست‌های ارتباط", Users],
          ["check-in", "پذیرش مشتری", ScanLine],
          ["wallets", "کیف پول پیامکی", Wallet],
          ["subscriptions", "اشتراک‌ها", Ticket],
          ["notifications", "اعلان‌ها", Bell],
          ["support", "پشتیبانی پرتایم", HelpCircle],
          ["guide", "راهنمای استفاده", BookOpen],
        ] as const);
  return (
    <>
      <section className="profile-hero">
        <Avatar name={account.displayName} />
        <h2>{account.displayName || "حساب کاربری"}</h2>
        <p dir="ltr">{account.maskedMobile || ""}</p>
      </section>
      <section className="profile-menu">
        {entries.map(([path, label, Icon]) => (
          <NavRow
            key={path}
            to={`/${role}/${path}`}
            icon={<Icon size={21} />}
            label={label}
          />
        ))}
        {error !== null && <ErrorBox error={error} />}
        <Button
          className="logout"
          busy={busy}
          onClick={async () => {
            setBusy(true);
            try {
              await logout();
              navigate(`/login/${role}`, { replace: true });
            } catch (e) {
              setError(e);
              setBusy(false);
            }
          }}
        >
          <LogOut size={20} /> خروج از حساب <ChevronLeft size={17} />
        </Button>
      </section>
    </>
  );
}
export function Guide() {
  const { role } = useSession();
  const items: Record<string, [string, string, string][]> = {
    customer: [
      [
        "عضویت در کسب‌وکار",
        "پروفایل کسب‌وکار را از فهرست باز کنید، درخواست عضویت و رضایت بفرستید و منتظر تأیید بمانید. دعوت کسب‌وکار را هم می‌توانید در ارتباط‌ها تأیید کنید.",
        "businesses",
      ],
      [
        "گرفتن نوبت",
        "کسب‌وکار عضو شده، خدمت، روز و ساعت آزاد را انتخاب کنید.",
        "appointments",
      ],
      [
        "پذیرش",
        "در محل کسب‌وکار کد پذیرش یک‌بارمصرف خود را نمایش دهید.",
        "check-in",
      ],
    ],
    provider: [
      [
        "ایجاد کسب‌وکار",
        "اطلاعات کسب‌وکار و دسته‌بندی آن را ثبت کنید.",
        "setup",
      ],
      [
        "تعریف خدمات و برنامه کاری",
        "خدمت، دوره مراجعه، ساعات کاری و مدت هر نوبت را تنظیم کنید.",
        "services",
      ],
      [
        "دعوت مشتری",
        "با QR یا شماره موبایل مشتری را دعوت کنید؛ درخواست عضویت مشتریان را هم در ارتباط‌ها بررسی و تأیید یا رد کنید.",
        "relationships",
      ],
      [
        "مدیریت درخواست‌ها",
        "درخواست نوبت مشتریان را تأیید یا رد کنید.",
        "appointments",
      ],
    ],
  };
  return (
    <>
      <h1>راهنمای شروع</h1>
      {(items[role] || []).map(([title, desc, path], i) => (
        <article className="card" key={path}>
          <span className="step">{fa(i + 1)}</span>
          <h2>{title}</h2>
          <p>{desc}</p>
          <Link className="secondary" to={`/${role}/${path}`}>
            رفتن به این بخش
          </Link>
        </article>
      ))}
    </>
  );
}
export function Unavailable({ title }: { title: string }) {
  return (
    <div className="card">
      <h1>{title}</h1>
      <p className="muted">این قابلیت هنوز در نسخه فعلی سرویس فعال نشده است.</p>
    </div>
  );
}

function FirstTimeGuide({ role }: { role: "customer" | "provider" }) {
  const key = `pertime:guide-dismissed:v1:${role}`,
    loc = useLocation();
  const [dismissed, setDismissed] = useState(() => {
    try {
      return localStorage.getItem(key) === "1";
    } catch {
      return false;
    }
  });
  if (dismissed || ![`/${role}`, `/${role}/home`].includes(loc.pathname))
    return null;
  const dismiss = () => {
    setDismissed(true);
    try {
      localStorage.setItem(key, "1");
    } catch {
      /* Storage optional; never save identity. */
    }
  };
  return (
    <section className="card onboarding-callout">
      <div className="row spread">
        <h2>شروع کار با پرتایم</h2>
        <button className="text-btn" onClick={dismiss}>
          بستن راهنما
        </button>
      </div>
      <p>
        {role === "customer"
          ? "۱. پروفایل کسب‌وکار را باز کنید. ۲. درخواست عضویت بفرستید یا دعوت را تأیید کنید. ۳. پس از عضویت، نوبت بگیرید."
          : "۱. کسب‌وکار خود را ثبت کنید. ۲. خدمات و ساعت کاری را تنظیم کنید. ۳. مشتریان را دعوت یا درخواست عضویت آنان را بررسی کنید."}
      </p>
      <Link className="secondary" to={`/${role}/guide`}>
        راهنمای گام‌به‌گام
      </Link>
    </section>
  );
}
