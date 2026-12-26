import { Route, Routes, Navigate } from "react-router-dom";
import { Entry, Login } from "../features/auth/Login";
import { RoleGuard } from "../features/auth/Session";
import { Layout, Profile, Guide, Unavailable } from "../features/shared/Layout";
import { lazy } from "react";
const Booking = lazy(() =>
  import("../features/shared/Booking").then((m) => ({ default: m.Booking })),
);
const CheckIn = lazy(() =>
  import("../features/shared/Relationships").then((m) => ({
    default: m.CheckIn,
  })),
);
const Relationships = lazy(() =>
  import("../features/shared/Relationships").then((m) => ({
    default: m.Relationships,
  })),
);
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
const PaymentCheckout = lazy(() =>
  import("../features/shared/Commercial").then((m) => ({
    default: m.PaymentCheckout,
  })),
);
const Support = lazy(() =>
  import("../features/shared/Support").then((m) => ({ default: m.Support })),
);
const Notifications = lazy(() =>
  import("../features/shared/Notifications").then((m) => ({
    default: m.Notifications,
  })),
);
const CustomerHome = lazy(() =>
  import("../features/customer/CustomerHome").then((m) => ({
    default: m.CustomerHome,
  })),
);
const CustomerDetails = lazy(() =>
  import("../features/customer/CustomerHome").then((m) => ({
    default: m.CustomerDetails,
  })),
);
const Explore = lazy(() =>
  import("../features/customer/Explore").then((m) => ({ default: m.Explore })),
);
const ProviderHome = lazy(() =>
  import("../features/provider/Provider").then((m) => ({
    default: m.ProviderHome,
  })),
);
const ProviderCategory = lazy(() =>
  import("../features/provider/Provider").then((m) => ({
    default: m.ProviderCategory,
  })),
);
const ProviderSchedule = lazy(() =>
  import("../features/provider/Provider").then((m) => ({
    default: m.ProviderSchedule,
  })),
);
const ProviderServices = lazy(() =>
  import("../features/provider/Provider").then((m) => ({
    default: m.ProviderServices,
  })),
);
const ProviderSetup = lazy(() =>
  import("../features/provider/Provider").then((m) => ({
    default: m.ProviderSetup,
  })),
);
const ProviderVisit = lazy(() =>
  import("../features/provider/Provider").then((m) => ({
    default: m.ProviderVisit,
  })),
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
export function App() {
  return (
    <Routes>
      <Route path="/" element={<Entry />} />
      <Route path="/login/:role" element={<Login />} />
      <Route
        path="/customer"
        element={
          <RoleGuard role="customer">
            <Layout />
          </RoleGuard>
        }
      >
        <Route index element={<CustomerHome />} />
        <Route path="home" element={<Navigate to="/customer" replace />} />
        <Route path="businesses" element={<Explore />} />
        <Route path="explore" element={<Explore />} />
        <Route path="details" element={<CustomerDetails />} />
        <Route path="appointments" element={<Booking />} />
        <Route path="booking" element={<Booking />} />
        <Route path="relationships" element={<Relationships />} />
        <Route path="check-in" element={<CheckIn />} />
        <Route path="notifications" element={<Notifications />} />
        <Route path="profile" element={<Profile />} />
        <Route path="guide" element={<Guide />} />
        <Route path="support" element={<Support />} />
      </Route>
      <Route
        path="/provider"
        element={
          <RoleGuard role="provider">
            <Layout />
          </RoleGuard>
        }
      >
        <Route index element={<ProviderHome />} />
        <Route path="home" element={<Navigate to="/provider" replace />} />
        <Route path="clients" element={<ProviderHome />} />
        <Route path="setup" element={<ProviderSetup />} />
        <Route path="onboarding" element={<ProviderSetup />} />
        <Route path="category" element={<ProviderCategory />} />
        <Route path="services" element={<ProviderServices />} />
        <Route path="schedule" element={<ProviderSchedule />} />
        <Route path="visit" element={<ProviderVisit />} />
        <Route path="history" element={<ProviderVisit />} />
        <Route path="appointments" element={<Booking />} />
        <Route path="requests" element={<Booking />} />
        <Route path="relationships" element={<Relationships />} />
        <Route path="check-in" element={<CheckIn />} />
        <Route path="notifications" element={<Notifications />} />
        <Route path="profile" element={<Profile />} />
        <Route path="guide" element={<Guide />} />
        <Route path="wallets" element={<Wallets />} />
        <Route
          path="wallet"
          element={<Navigate to="/provider/wallets" replace />}
        />
        <Route path="payment-checkout/:intent" element={<PaymentCheckout />} />
        <Route path="subscriptions" element={<Subscriptions />} />
        <Route path="support" element={<Support />} />
      </Route>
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
      <Route path="*" element={<Navigate to="/" replace />} />
    </Routes>
  );
}
