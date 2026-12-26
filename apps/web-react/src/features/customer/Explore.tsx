import { useEffect, useRef, useState } from "react";
import {
  useInfiniteQuery,
  useMutation,
  useQueryClient,
} from "@tanstack/react-query";
import { Bookmark, MapPin, Store, Search, CheckCircle2 } from "lucide-react";
import { Link } from "react-router-dom";
import { operations, id, type Business, type Category } from "../../lib/api";
import {
  Badge,
  Button,
  Empty,
  ErrorBox,
  Heading,
  Loading,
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
    mutationFn: (b: Business) =>
      operations.post("customer", `/customer/businesses/${id(b.id)}/saved`, {
        saved: !b.isSaved,
      }),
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
    <>
      <Heading
        title="کسب‌وکارها"
        description="کسب‌وکارهای عضو شده و کشف خدمات جدید"
      />
      <SearchField
        value={input}
        onChange={setInput}
        placeholder="جستجوی کسب‌وکار"
      />
      <div className="chips">
        <button
          className={!category && !saved ? "selected" : ""}
          onClick={() => {
            setCategory("");
            setSaved(false);
          }}
        >
          همه
        </button>
        <button
          className={saved ? "selected" : ""}
          onClick={() => setSaved(!saved)}
        >
          <Bookmark size={15} />
          نشان‌شده‌ها
        </button>
        {cats.map((c) => (
          <button
            key={c.id}
            className={category === String(c.id) ? "selected" : ""}
            onClick={() => setCategory(String(c.id))}
          >
            {c.name}
          </button>
        ))}
      </div>
      {page.isPending ? (
        <Loading count={6} />
      ) : page.isError && !page.data ? (
        <ErrorBox error={page.error} retry={() => void page.refetch()} />
      ) : !rows.length ? (
        <Empty>کسب‌وکاری یافت نشد.</Empty>
      ) : (
        <div className="explore-grid">
          {rows.map((b) => (
            <article className="business-card" key={b.id}>
              {b.hasPhoto && b.isMember ? (
                <img
                  loading="lazy"
                  src={`/api/v1/operations/customer/businesses/${id(b.id)}/photo`}
                  alt=""
                  onError={(e) => (e.currentTarget.hidden = true)}
                />
              ) : (
                <div className="business-fallback">
                  <Store size={42} />
                </div>
              )}
              {b.isMember && (
                <button
                  className={"save-icon " + (b.isSaved ? "saved" : "")}
                  aria-label={b.isSaved ? "حذف نشان" : "نشان کردن"}
                  disabled={save.isPending}
                  onClick={() => save.mutate(b)}
                >
                  <Bookmark
                    size={20}
                    fill={b.isSaved ? "currentColor" : "none"}
                  />
                </button>
              )}
              <div className="business-info">
                <h2>
                  {b.isMember ? (
                    <Link to={`/customer/details?business=${id(b.id)}`}>
                      {b.name}
                    </Link>
                  ) : (
                    b.name
                  )}
                </h2>
                <span>
                  <MapPin size={13} />
                  {b.city || "—"}
                </span>
                <div className="row wrap">
                  <Badge>
                    {b.categoryName || b.mainCategoryName || "خدمات"}
                  </Badge>
                  {b.isMember && (
                    <Badge tone="good">
                      <CheckCircle2 size={12} />
                      عضو
                    </Badge>
                  )}
                </div>
                {b.isMember ? (
                  <Link
                    className="card-action"
                    to={`/customer/appointments?businessId=${id(b.id)}`}
                  >
                    گرفتن نوبت
                  </Link>
                ) : (
                  <Link className="card-action" to="/customer/relationships">
                    راهنمای عضویت
                  </Link>
                )}
              </div>
            </article>
          ))}
        </div>
      )}
      {save.isError && <ErrorBox error={save.error} />}
      <div ref={marker} />
      {page.isFetchingNextPage && <Loading count={2} />}{" "}
      {page.hasNextPage && !page.isFetchingNextPage && (
        <Button className="secondary" onClick={() => void page.fetchNextPage()}>
          نمایش بیشتر
        </Button>
      )}
      {page.isFetchNextPageError && (
        <ErrorBox error={page.error} retry={() => void page.fetchNextPage()} />
      )}
    </>
  );
}
