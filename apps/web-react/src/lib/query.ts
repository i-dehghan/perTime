import { useQuery, useMutation, useQueryClient } from "@tanstack/react-query";
import { operations, type Role } from "./api";
export function useApi<T>(role: Role, path: string, enabled = true) {
  return useQuery({
    queryKey: [role, path],
    queryFn: ({ signal }) => operations.get<T>(role, path, signal),
    enabled,
    retry: (attempt, error) =>
      attempt < 1 &&
      !(
        error instanceof Error &&
        "status" in error &&
        Number(error.status) < 500
      ),
  });
}
export function useWrite(role: Role) {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: ({ path, body }: { path: string; body: unknown }) =>
      operations.post(role, path, body),
    onSuccess: () => qc.invalidateQueries({ queryKey: [role] }),
  });
}
