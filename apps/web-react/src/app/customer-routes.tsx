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
const PublicBusinessProfile = lazy(() =>
  import("../features/customer/PublicBusinessProfile").then((m) => ({
    default: m.PublicBusinessProfile,
  })),
);
export function customerRoutes() {
  return (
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
      <Route
        path="businesses/:businessId"
        element={<PublicBusinessProfile />}
      />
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
  );
}
