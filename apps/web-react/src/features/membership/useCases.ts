import { useMutation, useQueryClient } from "@tanstack/react-query";
import { id, operations } from "../../lib/api";
import { useApi } from "../../lib/query";
import type {
  MembershipRequestResult,
  PublicBusinessProfile,
} from "./contracts";

export const publicBusinessProfilePath = (business: string) =>
  `/customer/explore/${id(business)}`;
export const businessProfileUrl = (business: string) =>
  `/customer/businesses/${id(business)}`;

export function usePublicBusinessProfile(business: string) {
  return useApi<PublicBusinessProfile>(
    "customer",
    publicBusinessProfilePath(business),
    /^[1-9][0-9]*$/.test(business),
  );
}

/** Infrastructure-facing typed membership port; UI consumes this use case, not raw request details. */
export const membershipPort = {
  request: (businessId: string) =>
    operations.post<MembershipRequestResult>(
      "customer",
      "/customer/relationships/request",
      { businessId },
    ),
};

export function useRequestMembership() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: membershipPort.request,
    onSuccess: () => qc.invalidateQueries({ queryKey: ["customer"] }),
  });
}
