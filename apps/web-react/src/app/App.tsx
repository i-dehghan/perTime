import { Route, Routes, Navigate } from "react-router-dom";
import { Entry, Login } from "../features/auth/Login";
import { customerRoutes } from "./customer-routes";
import { providerRoutes } from "./provider-routes";
import { adminRoutes } from "./admin-routes";
export function App() {
  return (
    <Routes>
      <Route path="/" element={<Entry />} />
      <Route path="/login/:role" element={<Login />} />
      {customerRoutes()}
      {providerRoutes()}
      {adminRoutes()}
      <Route path="*" element={<Navigate to="/" replace />} />
    </Routes>
  );
}
