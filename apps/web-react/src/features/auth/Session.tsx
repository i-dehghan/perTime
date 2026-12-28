import { createContext, useContext, type ReactNode } from "react";
import { useQuery, useQueryClient } from "@tanstack/react-query";
import { Navigate, useLocation } from "react-router-dom";
import { identity, ApiError, type Identity, type Role } from "../../lib/api";
import { ErrorBox, Loading } from "../shared/ui";
import { BookingRealtime } from "./BookingRealtime";
const RoleContext = createContext<{
  role: Role;
  account: Identity;
  logout: () => Promise<void>;
} | null>(null);
export function useSession() {
  const ctx = useContext(RoleContext);
  if (!ctx) throw new Error("Authenticated panel required");
  return ctx;
}
export function useIdentity(role: Role) {
  return useQuery({
    queryKey: [role, "identity"],
    queryFn: ({ signal }) => identity.get<Identity>(role, "/me", signal),
    retry: false,
    staleTime: 30_000,
  });
}
export function RoleGuard({
  role,
  children,
}: {
  role: Role;
  children: ReactNode;
}) {
  const session = useIdentity(role),
    loc = useLocation(),
    qc = useQueryClient();
  if (session.isPending)
    return (
      <main className="gate">
        <Loading />
      </main>
    );
  if (session.isError) {
    if (
      session.error instanceof ApiError &&
      [401, 403].includes(session.error.status)
    )
      return (
        <Navigate
          to={`/login/${role}`}
          state={{ returnTo: loc.pathname + loc.search }}
          replace
        />
      );
    return (
      <main className="gate">
        <ErrorBox error={session.error} retry={() => void session.refetch()} />
      </main>
    );
  }
  if (session.data?.role !== role)
    return <Navigate to={`/login/${role}`} replace />;
  return (
    <RoleContext.Provider
      value={{
        role,
        account: session.data,
        logout: async () => {
          await identity.post(role, "/logout", {});
          await qc.cancelQueries({ queryKey: [role] });
          qc.removeQueries({ queryKey: [role] });
        },
      }}
    >
      <BookingRealtime role={role} accountId={session.data.accountId} />
      {children}
    </RoleContext.Provider>
  );
}
