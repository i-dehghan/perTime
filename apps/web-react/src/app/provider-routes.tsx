import { Route, Navigate } from "react-router-dom";
import { RoleGuard } from "../features/auth/Session";
import { Layout, Profile, Guide } from "../features/shared/Layout";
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
export function providerRoutes() {
  return (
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
        <Route path="edit" element={<ProviderSetup />} />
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
  );
}
