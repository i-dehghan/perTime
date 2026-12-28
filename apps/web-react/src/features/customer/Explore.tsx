import { useEffect, useRef, useState } from "react";
import {
  useInfiniteQuery,
  useMutation,
  useQueryClient,
} from "@tanstack/react-query";
import {
  Bookmark,
  MapPin,
  Bell,
  BellOff,
  ChevronLeft,
  CheckCircle2,
} from "lucide-react";
import { Link } from "react-router-dom";
import "./customer-parity.css";
import "./business-public-profile.css";
import { businessProfileUrl } from "../membership/useCases";
import { membershipStatusText } from "../membership/contracts";
import { operations, id, type Business, type Category } from "../../lib/api";
import {
  Badge,
  Button,
  Empty,
  ErrorBox,
  Heading,
  SearchField,
} from "../shared/ui";
interface ExploreResponse {
  items: Business[];
  hasMore: boolean;
  categories: Category[];
}
export function Explore() {
  const [input, setInput] = useState(""),
    [query, setQuery] = useState(""),
    [category, setCategory] = useState(""),
    [saved, setSaved] = useState(false);
  const marker = useRef<HTMLDivElement>(null),
    qc = useQueryClient();
  useEffect(() => {
    const t = setTimeout(() => setQuery(input.trim()), 250);
    return () => clearTimeout(t);
  }, [input]);
  const page = useInfiniteQuery({
    queryKey: ["customer", "explore", query, category, saved],
    initialPageParam: null as null | { afterId: string; afterMember: boolean },
    queryFn: ({ signal, pageParam }) => {
      const params = new URLSearchParams({
        size: "12",
        query,
        category,
        savedOnly: String(saved),
      });
      if (pageParam) {
        params.set("afterId", pageParam.afterId);
        params.set("afterMember", String(pageParam.afterMember));
      }
      return operations.get<ExploreResponse>(
        "customer",
        "/customer/explore?" + params,
        signal,
      );
    },
    getNextPageParam: (last) => {
      const tail = last.items.at(-1);
      return last.hasMore && tail
        ? { afterId: String(tail.id), afterMember: !!tail.isMember }
        : undefined;
    },
  });
  const save = useMutation({
    mutationFn: ({
      business: b,
      action,
    }: {
      business: Business;
      action: "save" | "mute";
    }) =>
      action === "save"
        ? operations.post(
            "customer",
            `/customer/businesses/${id(b.id)}/saved`,
            { saved: !b.isSaved },
          )
        : operations.post(
            "customer",
            `/customer/businesses/${id(b.id)}/reminder-enabled`,
            { enabled: !!b.isMuted },
          ),
    onSuccess: () => qc.invalidateQueries({ queryKey: ["customer"] }),
  });
  useEffect(() => {
    if (!marker.current || !("IntersectionObserver" in window)) return;
    const o = new IntersectionObserver(
      (entries) => {
        if (
          entries.some((e) => e.isIntersecting) &&
          page.hasNextPage &&
          !page.isFetchingNextPage &&
          !page.isFetchNextPageError
        )
          void page.fetchNextPage();
      },
      { rootMargin: "160px" },
    );
    o.observe(marker.current);
    return () => o.disconnect();
  }, [
    page.hasNextPage,
    page.isFetchingNextPage,
    page.isFetchNextPageError,
    page.fetchNextPage,
  ]);
  const rows = [
    ...new Map(
      page.data?.pages.flatMap((p) => p.items).map((b) => [String(b.id), b]) ??
        [],
    ).values(),
  ];
  const cats = page.data?.pages[0]?.categories ?? [];
  return (
    <div className="explore-parity">
      <Heading
        title="کسب‌وکارها"
        description="ابتدا عضویت‌های شما، سپس سایر کسب‌وکارها"
      />
      <SearchField
        value={input}
        onChange={setInput}
        placeholder="جستجوی کسب‌وکار"
      />
      <div className="chips">
        <button
          aria-pressed={!category && !saved}
          className={!category && !saved ? "selected" : ""}
          onClick={() => {
            setCategory("");
            setSaved(false);
          }}
        >
          همه
        </button>
        <button
          aria-pressed={saved}
          className={saved ? "selected" : ""}
          onClick={() => setSaved(!saved)}
        >
          <Bookmark size={15} />
          نشان‌شده‌ها
        </button>
        {cats.map((c) => (
          <button
            key={c.id}
            aria-pressed={category === String(c.id)}
            className={category === String(c.id) ? "selected" : ""}
            onClick={() => setCategory(String(c.id))}
          >
            {c.name}
          </button>
        ))}
      </div>
      {page.isPending ? (
        <ExploreSkeleton count={6} />
      ) : page.isError && !page.data ? (
        <ErrorBox error={page.error} retry={() => void page.refetch()} />
      ) : !rows.length ? (
        <Empty>
          {saved ? "کسب‌وکار نشان‌شده‌ای وجود ندارد." : "کسب‌وکاری یافت نشد."}
        </Empty>
      ) : (
        <div className="explore-grid" aria-busy={page.isFetchingNextPage}>
          {rows.map((b, index) => (
            <ExploreEntry
              key={b.id}
              business={b}
              section={index === 0 || rows[index - 1].isMember !== b.isMember}
              busy={save.isPending}
              onChange={(action) => save.mutate({ business: b, action })}
            />
          ))}
        </div>
      )}
      {save.isError && <ErrorBox error={save.error} />}
      <div ref={marker} />
      {page.isFetchingNextPage && <ExploreSkeleton count={2} />}{" "}
      {page.hasNextPage &&
        !page.isFetchingNextPage &&
        !page.isFetchNextPageError && (
          <Button
            className="secondary"
            onClick={() => void page.fetchNextPage()}
          >
            نمایش بیشتر
          </Button>
        )}
      {page.isFetchNextPageError && (
        <ErrorBox error={page.error} retry={() => void page.fetchNextPage()} />
      )}
      {!page.hasNextPage && rows.length > 0 && (
        <p className="explore-end" role="status">
          {new Intl.NumberFormat("fa-IR").format(rows.length)} کسب‌وکار • پایان
          فهرست
        </p>
      )}
      <p className="muted home-hint">
        برای عضویت، پروفایل کسب‌وکار را باز کنید و درخواست عضویت بفرستید.
      </p>
      <Link className="secondary" to="/customer/relationships">
        درخواست‌های عضویت و ارتباط
      </Link>
    </div>
  );
}
function ExploreSkeleton({ count }: { count: number }) {
  return (
    <div
      className="explore-grid explore-skeleton-grid"
      role="status"
      aria-label="در حال بارگذاری کسب‌وکارها"
    >
      {Array.from({ length: count }, (_, i) => (
        <div className="explore-skeleton" key={i} aria-hidden="true">
          <i />
          <i />
          <i />
        </div>
      ))}
    </div>
  );
}
function ExploreEntry({
  business: b,
  section,
  busy,
  onChange,
}: {
  business: Business;
  section: boolean;
  busy: boolean;
  onChange: (action: "save" | "mute") => void;
}) {
  const [failed, setFailed] = useState(false);
  return (
    <>
      {section && (
        <h2 className="explore-section-title">
          {b.isMember ? "عضویت‌های من" : "سایر کسب‌وکارها"}
        </h2>
      )}
      <article
        className={`explore-entry ${b.isMember ? "member" : "discovery"}`}
        data-business-id={b.id}
        data-member={!!b.isMember}
      >
        <div className="explore-cover">
          <Link
            className="explore-cover-link"
            to={businessProfileUrl(String(b.id))}
            aria-label={`مشاهده پروفایل ${b.name}`}
          />
          <span className="explore-mark" aria-hidden="true">
            {b.name.slice(0, 1)}
          </span>
          {b.isMember && b.hasPhoto && !failed && (
            <>
              <img
                className="explore-photo"
                src={`/api/v1/operations/customer/businesses/${id(b.id)}/photo`}
                loading="lazy"
                alt=""
                onError={() => setFailed(true)}
              />
              <span className="explore-photo-shade" aria-hidden="true" />
            </>
          )}
          {b.isMember && (
            <button
              className="explore-bookmark"
              aria-label={`${b.isSaved ? "حذف نشان" : "نشان کردن"} ${b.name}`}
              aria-pressed={!!b.isSaved}
              disabled={busy}
              onClick={() => onChange("save")}
            >
              <Bookmark size={20} fill={b.isSaved ? "currentColor" : "none"} />
            </button>
          )}
          <div className="explore-card-copy">
            <h3>{b.name}</h3>
            {b.city && (
              <small>
                <MapPin size={13} />
                {b.city}
              </small>
            )}
            <span className="explore-category">
              {b.categoryName || b.mainCategoryName || "بدون دسته‌بندی"}
            </span>
            <small>
              {b.isMember ? (
                <>
                  <CheckCircle2 size={12} /> عضو هستید
                </>
              ) : (
                membershipStatusText(b)
              )}
            </small>
          </div>
        </div>
        {b.isMember ? (
          <div className="explore-actions">
            <Link
              className="explore-book"
              to={`/customer/appointments?businessId=${id(b.id)}`}
            >
              گرفتن نوبت <ChevronLeft size={14} />
            </Link>
            <button
              className="explore-mute"
              aria-pressed={!!b.isMuted}
              aria-label={`${b.isMuted ? "فعال کردن یادآوری" : "بی‌صدا کردن"} ${b.name}`}
              title={b.isMuted ? "فعال کردن یادآوری" : "بی‌صدا کردن"}
              disabled={busy}
              onClick={() => onChange("mute")}
            >
              {b.isMuted ? <BellOff size={17} /> : <Bell size={17} />}
            </button>
          </div>
        ) : (
          <Link className="explore-book" to={businessProfileUrl(String(b.id))}>
            {b.membershipState === "pending"
              ? "مشاهده وضعیت درخواست"
              : "مشاهده پروفایل"}{" "}
            <ChevronLeft size={14} />
          </Link>
        )}
      </article>
    </>
  );
}
