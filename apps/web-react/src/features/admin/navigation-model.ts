import {
  Home,
  Users,
  Store,
  Layers,
  ClipboardList,
  Settings,
  BookOpen,
  Calendar,
  Bell,
  Ticket,
  Wallet,
  BarChart3,
  HelpCircle,
} from "lucide-react";

export const adminNavigation = [
  { title: "نمای کلی", pages: [{ path: "", label: "داشبورد", Icon: Home }] },
  {
    title: "مدیریت کسب‌وکار",
    pages: [
      { path: "users", label: "مشتریان", Icon: Users },
      { path: "businesses", label: "کسب‌وکارها", Icon: Store },
      { path: "categories", label: "دسته‌بندی‌ها", Icon: Layers },
      { path: "services", label: "خدمات", Icon: ClipboardList },
      { path: "fields", label: "فیلدهای اختصاصی", Icon: Settings },
    ],
  },
  {
    title: "عملیات",
    pages: [
      { path: "visits", label: "مراجعات", Icon: BookOpen },
      { path: "bookings", label: "نوبت‌ها", Icon: Calendar },
      { path: "notifications", label: "اعلان‌ها", Icon: Bell },
      { path: "settings", label: "تنظیمات یادآوری", Icon: Settings },
    ],
  },
  {
    title: "مالی و پشتیبانی",
    pages: [
      { path: "subscriptions", label: "اشتراک و پلن‌ها", Icon: Ticket },
      { path: "wallets", label: "کیف پول پیامکی", Icon: Wallet },
      {
        path: "financial-report",
        label: "گزارش مالی و پیامک",
        Icon: BarChart3,
      },
      { path: "support", label: "پشتیبانی", Icon: HelpCircle },
    ],
  },
] as const;

export const adminPages = adminNavigation.flatMap((group) => [...group.pages]);
export function normalizeNavigation(value: string) {
  return value
    .normalize("NFKC")
    .replace(/[يى]/g, "ی")
    .replace(/ك/g, "ک")
    .replace(/[\s\u200c\u200dـ]/g, "")
    .toLowerCase();
}
export function filterAdminNavigation(query: string) {
  const match = normalizeNavigation(query);
  return adminNavigation
    .map((group) => ({
      title: group.title,
      pages: group.pages.filter(
        (page) =>
          normalizeNavigation(page.label).includes(match) ||
          normalizeNavigation(group.title).includes(match),
      ),
    }))
    .filter((group) => group.pages.length > 0);
}
