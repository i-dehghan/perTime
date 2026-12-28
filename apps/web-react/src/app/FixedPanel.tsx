import { Route, Routes, Navigate, useParams } from "react-router-dom";
import type { ReactElement } from "react";
import { Login } from "../features/auth/Login";
import type { Role } from "../lib/api";

function OwnLogin({ role }: { role: Role }) {
  const params = useParams();
  if (params.role !== role) return <Navigate to={`/login/${role}`} replace />;
  return <Login />;
}

/** Only the intended panel's route graph is imported by its entrypoint. */
export function FixedPanel({ role, route }: { role: Role; route: ReactElement }) {
  return (
    <Routes>
      <Route path="/login/:role" element={<OwnLogin role={role} />} />
      {route}
      <Route path="*" element={<Navigate to={`/login/${role}`} replace />} />
    </Routes>
  );
}
