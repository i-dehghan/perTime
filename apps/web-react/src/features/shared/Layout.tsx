import { useState, useEffect, useRef, Suspense, type ReactNode } from "react";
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
  Menu,
  Search,
  X,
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
import { adminPages, filterAdminNavigation } from "../admin/navigation-model";
export function Layout() {
  const { role, account, logout } = useSession(),
    navigate = useNavigate();
  const [error, setError] = useState<unknown>(null),
    [busy, setBusy] = useState(false),
    [menu, setMenu] = useState(false);
  const [query, setQuery] = useState("");
  const [compact, setCompact] = useState(
    () => window.matchMedia("(max-width: 850px)").matches,
  );
  const menuButton = useRef<HTMLButtonElement>(null);
  const menuSearch = useRef<HTMLInputElement>(null);
  const menuPanel = useRef<HTMLElement>(null);
  const location = useLocation();
  const closeMenu = () => {
    setMenu(false);
    setQuery("");
    requestAnimationFrame(() => menuButton.current?.focus());
  };
  useEffect(() => {
    const media = window.matchMedia("(max-width: 850px)");
    const change = () => {
      setCompact(media.matches);
      setMenu(false);
    };
    media.addEventListener("change", change);
    return () => media.removeEventListener("change", change);
  }, []);
  useEffect(() => {
    if (menu && compact) menuSearch.current?.focus();
  }, [menu, compact]);
  useEffect(() => {
    setMenu(false);
    setQuery("");
  }, [location.pathname]);
  const currentPage = adminPages.find(
    (page) =>
      location.pathname.replace(/\/$/, "") ===
      "/admin" + (page.path ? "/" + page.path : ""),
  );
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
        {menu && compact && (
          <button
            className="admin-menu-backdrop"
            aria-label="بستن منو"
            tabIndex={-1}
            onClick={closeMenu}
          />
        )}
        <aside
          id="admin-navigation"
          ref={menuPanel}
          className={menu ? "open" : ""}
          role={menu && compact ? "dialog" : undefined}
          aria-modal={menu && compact ? true : undefined}
          aria-label="ناوبری مدیریت"
          onKeyDown={(event) => {
            if (!menu || !compact) return;
            if (event.key === "Escape") {
              event.preventDefault();
              closeMenu();
            }
            if (event.key !== "Tab") return;
            const controls = Array.from(
              menuPanel.current?.querySelectorAll<HTMLElement>(
                "button:not(:disabled), input, a[href]",
              ) ?? [],
            ).filter((element) => element.getClientRects().length > 0);
            const first = controls[0],
              last = controls.at(-1);
            if (event.shiftKey && document.activeElement === first) {
              event.preventDefault();
              last?.focus();
            } else if (!event.shiftKey && document.activeElement === last) {
              event.preventDefault();
              first?.focus();
            }
          }}
        >
          <div className="admin-sidebar-brand">
            <Link to="/admin" onClick={closeMenu}>
              <Brand />
            </Link>
            {compact && (
              <button
                className="icon-btn"
                type="button"
                aria-label="بستن ناوبری"
                onClick={closeMenu}
              >
                <X size={20} />
              </button>
            )}
          </div>
          <div className="admin-who">
            <Avatar name={account.displayName} />
            <div>
              <strong>{account.displayName || "مدیر"}</strong>
              <small>مدیریت پرتایم</small>
            </div>
          </div>
          <div className="admin-nav-search">
            <Search size={16} aria-hidden="true" />
            <input
              ref={menuSearch}
              type="search"
              aria-label="جستجوی منو"
              placeholder="جستجو در منو"
              value={query}
              onChange={(event) => setQuery(event.target.value)}
            />
            {query && (
              <button
                className="icon-btn"
                type="button"
                aria-label="پاک کردن جستجو"
                onClick={() => {
                  setQuery("");
                  menuSearch.current?.focus();
                }}
              >
                <X size={15} />
              </button>
            )}
          </div>
          <nav aria-label="منوی مدیریت">
            {filterAdminNavigation(query).map((group) => (
              <section
                key={group.title}
                className="admin-nav-group"
                aria-label={group.title}
              >
                <h2>{group.title}</h2>
                {group.pages.map(({ path, label, Icon }) => (
                  <NavLink
                    end={path === ""}
                    onClick={() => {
                      if (compact) closeMenu();
                      else setQuery("");
                    }}
                    key={path}
                    to={"/admin" + (path ? "/" + path : "")}
                  >
                    <Icon size={18} aria-hidden="true" />
                    {label}
                  </NavLink>
                ))}
              </section>
            ))}
            {!filterAdminNavigation(query).length && (
              <p className="admin-nav-empty" role="status">
                نتیجه‌ای یافت نشد.
              </p>
            )}
          </nav>
          <Button className="logout" busy={busy} onClick={() => void signOut()}>
            <LogOut size={18} />
            خروج از حساب
          </Button>
        </aside>
        <div className="admin-main" inert={menu && compact}>
          <header>
            <button
              className="icon-btn menu-toggle"
              ref={menuButton}
              type="button"
              aria-expanded={menu}
              aria-controls="admin-navigation"
              onClick={() => setMenu(true)}
              aria-label="منو"
            >
              <Menu />
            </button>
            <div className="admin-header-context">
              <small>پنل مدیریت مرکزی</small>
              <strong>{currentPage?.label ?? "مدیریت پرتایم"}</strong>
            </div>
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
