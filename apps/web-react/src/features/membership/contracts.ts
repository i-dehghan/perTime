export type MembershipDirection = "customer" | "provider";
export type MembershipState = "pending" | "granted" | "rejected" | "revoked";
export type MembershipStatus = {
  membershipState?: MembershipState | null;
  direction?: MembershipDirection | null;
};

export interface PublicBusinessProfile extends MembershipStatus {
  id: string;
  name: string;
  city?: string;
  categoryId: string | null;
  categoryName?: string | null;
  mainCategoryId?: string | null;
  mainCategoryName?: string | null;
  isMember: boolean;
  hasPhoto: boolean;
  isSaved: boolean;
  isMuted: boolean;
}
export interface MembershipRequestResult {
  id: string;
  state: MembershipState;
  direction: MembershipDirection;
}
export function membershipStatusText(status: MembershipStatus): string {
  switch (status.membershipState) {
    case "pending":
      return status.direction === "customer"
        ? "در انتظار تأیید کسب‌وکار"
        : "دعوت در انتظار رضایت شما";
    case "granted":
      return "عضو هستید";
    case "rejected":
      return "درخواست رد شده";
    case "revoked":
      return "رضایت لغو شده";
    default:
      return "هنوز عضو نیستید";
  }
}
export function customerActions(
  state: MembershipState,
  direction: MembershipDirection,
): ("granted" | "rejected" | "revoked")[] {
  if (state === "granted") return ["revoked"];
  if (state === "pending" && direction === "provider")
    return ["granted", "rejected"];
  return [];
}
export function providerActions(
  state: MembershipState,
  direction: MembershipDirection,
): ("granted" | "rejected")[] {
  return state === "pending" && direction === "customer"
    ? ["granted", "rejected"]
    : [];
}
