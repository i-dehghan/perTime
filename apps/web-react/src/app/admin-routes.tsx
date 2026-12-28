import { Route, Navigate } from "react-router-dom";
import { RoleGuard } from "../features/auth/Session";
import { Layout, Profile, Guide } from "../features/shared/Layout";
import { lazy } from "react";
const Subscriptions = lazy(() =>
  import("../features/shared/Commercial").then((m) => ({
    default: m.Subscriptions,
  })),
);
const Wallets = lazy(() =>
  import("../features/shared/Commercial").then((m) => ({ default: m.Wallets })),
);
const FinancialReport = lazy(() =>
  import("../features/shared/Commercial").then((m) => ({
    default: m.FinancialReport,
  })),
);
const Support = lazy(() =>
  import("../features/shared/Support").then((m) => ({ default: m.Support })),
);
const AdminDashboard = lazy(() =>
  import("../features/admin/Admin").then((m) => ({
    default: m.AdminDashboard,
  })),
);
const AdminBusinesses = lazy(() =>
  import("../features/admin/Admin").then((m) => ({
    default: m.AdminBusinesses,
  })),
);
const AdminCategories = lazy(() =>
  import("../features/admin/Admin").then((m) => ({
    default: m.AdminCategories,
  })),
);
const AdminFields = lazy(() =>
  import("../features/admin/Admin").then((m) => ({ default: m.AdminFields })),
);
const AdminRecords = lazy(() =>
  import("../features/admin/Admin").then((m) => ({ default: m.AdminRecords })),
);
const AdminSettings = lazy(() =>
  import("../features/admin/Admin").then((m) => ({ default: m.AdminSettings })),
);
export function adminRoutes() {
  return (
      <Route
        path="/admin"
        element={
          <RoleGuard role="admin">
            <Layout />
          </RoleGuard>
        }
      >
        <Route index element={<AdminDashboard />} />
        <Route path="businesses" element={<AdminBusinesses />} />
        <Route path="categories" element={<AdminCategories />} />
        <Route path="fields" element={<AdminFields />} />
        <Route path="settings" element={<AdminSettings />} />
        <Route path="support" element={<Support />} />
        {[
          ["users", "مشتریان"],
          ["services", "خدمات"],
          ["visits", "مراجعات"],
          ["bookings", "نوبت‌ها"],
          ["notifications", "اعلان‌ها"],
        ].map(([screen, title]) => (
          <Route
            key={screen}
            path={screen}
            element={
              <AdminRecords key={screen} screen={screen} title={title} />
            }
          />
        ))}
        <Route path="subscriptions" element={<Subscriptions />} />
        <Route path="wallets" element={<Wallets />} />
        <Route path="financial-report" element={<FinancialReport />} />
      </Route>
  );
}
