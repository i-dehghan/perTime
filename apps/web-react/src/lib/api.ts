export type Role = "customer" | "provider" | "admin";
export interface Identity {
  accountId: string;
  role: Role;
  displayName?: string;
  maskedMobile?: string;
}
export interface Business {
  id: string;
  name: string;
  categoryId: string | null;
  categoryName?: string | null;
  mainCategoryId?: string | null;
  mainCategoryName?: string | null;
  province?: string;
  city?: string;
  address?: string;
  bookingCapacity?: number;
  isMember?: boolean;
  membershipState?: "pending" | "granted" | "rejected" | "revoked" | null;
  direction?: "provider" | "customer" | null;
  isSaved?: boolean;
  hasPhoto?: boolean;
  isMuted?: boolean;
  ownerName?: string;
  ownerHint?: string;
  status?: string;
}
export interface Category {
  id: string;
  name: string;
  parentId?: string | null;
  defaultIntervalDays?: number | null;
  isActive?: boolean;
}
export interface Service {
  id: string;
  name: string;
  categoryId?: string;
  intervalDays?: number;
  durationMinutes?: number | null;
  recurrenceUnit?: "hour" | "day" | "month" | "year";
  isActive?: boolean;
}
export interface Notice {
  id: string;
  kind: string;
  message: string;
  createdUtc: string;
  readUtc: string | null;
}
export interface Booking {
  id: string;
  businessServiceId: string;
  serviceName: string;
  serviceOffered?: boolean;
  categoryId?: string;
  customerName?: string;
  date: string;
  start: string;
  end: string;
  status: string;
}
export interface Slot {
  start: string;
  end: string;
}
export interface OtpChallenge {
  challengeId: string;
  resendSeconds: number;
  expiresSeconds: number;
  testCode?: string;
}
export interface AccessMode {
  testAuthentication: boolean;
  adminPasswordEnabled: boolean;
  independentSessions?: boolean;
}
export class ApiError extends Error {
  constructor(
    public status: number,
    message: string,
  ) {
    super(message);
    this.name = "ApiError";
  }
}
function explanation(status: number) {
  return (
    (
      {
        401: "ابتدا وارد حساب شوید.",
        403: "شما به این اطلاعات دسترسی ندارید.",
        404: "این بخش یا داده در نسخه فعلی سرویس در دسترس نیست.",
        409: "وضعیت درخواست تغییر کرده است یا زمان انتخابی دیگر آزاد نیست.",
        422: "اطلاعات واردشده را بررسی کنید.",
        429: "تعداد درخواست‌ها بیش از حد مجاز است؛ کمی صبر کنید.",
        503: "سرویس موقتاً در دسترس نیست.",
      } as Record<number, string>
    )[status] || "ارتباط با سرور برقرار نشد."
  );
}
export async function request<T>(
  role: Role,
  namespace: "identity" | "operations",
  path: string,
  method: "GET" | "POST" = "GET",
  body?: unknown,
  signal?: AbortSignal,
): Promise<T> {
  const response = await fetch(`/api/v1/${namespace}${path}`, {
    method,
    credentials: "same-origin",
    cache: "no-store",
    signal,
    headers: {
      Accept: "application/json",
      "X-PerTime-Panel": role,
      ...(method === "POST"
        ? { "X-PerTime-Identity": "1", "Content-Type": "application/json" }
        : {}),
    },
    ...(method === "POST" ? { body: JSON.stringify(body ?? {}) } : {}),
  });
  if (!response.ok)
    throw new ApiError(response.status, explanation(response.status));
  if (response.status === 204) return undefined as T;
  const content = response.headers.get("content-type");
  if (!content?.includes("application/json"))
    throw new ApiError(502, "پاسخ سرویس معتبر نیست.");
  return response.json() as Promise<T>;
}
export const identity = {
  get: <T>(r: Role, p: string, s?: AbortSignal) =>
    request<T>(r, "identity", p, "GET", undefined, s),
  post: <T>(r: Role, p: string, b: unknown) =>
    request<T>(r, "identity", p, "POST", b),
};
export const operations = {
  get: <T>(r: Role, p: string, s?: AbortSignal) =>
    request<T>(r, "operations", p, "GET", undefined, s),
  post: <T = void>(r: Role, p: string, b: unknown) =>
    request<T>(r, "operations", p, "POST", b),
};
export const id = (value: unknown) => encodeURIComponent(String(value));
export async function list<T>(
  r: Role,
  path: string,
  s?: AbortSignal,
): Promise<T[]> {
  const result: T[] = [];
  for (let page = 1; page <= 100; page++) {
    const rows = await operations.get<T[]>(
      r,
      `${path}${path.includes("?") ? "&" : "?"}page=${page}&size=100`,
      s,
    );
    result.push(...rows);
    if (rows.length < 100) return result;
  }
  throw new Error("تعداد نتایج بیش از ظرفیت نمایش است.");
}

// Photos are sent as raw bytes; Laravel checks media signature, dimensions and re-encodes before storage.
export async function uploadBusinessPhoto(
  businessId: string,
  file: File,
): Promise<void> {
  if (
    !["image/jpeg", "image/png", "image/webp"].includes(file.type) ||
    file.size === 0 ||
    file.size > 4 * 1024 * 1024
  )
    throw new Error("عکس باید JPEG، PNG یا WebP و حداکثر ۴ مگابایت باشد.");
  const result = await fetch(
    `/api/v1/operations/provider/businesses/${id(businessId)}/photo`,
    {
      method: "POST",
      credentials: "same-origin",
      cache: "no-store",
      headers: {
        "X-PerTime-Panel": "provider",
        "X-PerTime-Identity": "1",
        "Content-Type": file.type,
        Accept: "application/json",
      },
      body: file,
    },
  );
  if (result.status !== 204)
    throw new ApiError(
      result.ok ? 502 : result.status,
      explanation(result.ok ? 502 : result.status),
    );
}

// Only the provider's role cookie and the existing CSRF guard may remove a photo.
export async function removeBusinessPhoto(businessId: string): Promise<void> {
  const result = await fetch(
    `/api/v1/operations/provider/businesses/${id(businessId)}/photo`,
    {
      method: "DELETE",
      credentials: "same-origin",
      cache: "no-store",
      headers: {
        "X-PerTime-Panel": "provider",
        "X-PerTime-Identity": "1",
        Accept: "application/json",
      },
    },
  );
  if (result.status !== 204)
    throw new ApiError(
      result.ok ? 502 : result.status,
      explanation(result.ok ? 502 : result.status),
    );
}
