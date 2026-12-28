import { describe, expect, it } from "vitest";
import {
  customerActions,
  providerActions,
  membershipStatusText,
} from "./contracts";
describe("directional membership decisions", () => {
  it("only allows the invited customer to approve/reject provider invitations", () => {
    expect(customerActions("pending", "provider")).toEqual([
      "granted",
      "rejected",
    ]);
    expect(providerActions("pending", "provider")).toEqual([]);
  });
  it("only allows the provider to approve/reject customer requests", () => {
    expect(customerActions("pending", "customer")).toEqual([]);
    expect(providerActions("pending", "customer")).toEqual([
      "granted",
      "rejected",
    ]);
    expect(
      membershipStatusText({
        membershipState: "pending",
        direction: "customer",
      }),
    ).toBe("در انتظار تأیید کسب‌وکار");
  });
  it("keeps granted revocation and terminal decisions distinct", () => {
    expect(customerActions("granted", "customer")).toEqual(["revoked"]);
    expect(providerActions("revoked", "customer")).toEqual([]);
    expect(customerActions("rejected", "provider")).toEqual([]);
  });
});
