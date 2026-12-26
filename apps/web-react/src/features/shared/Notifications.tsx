import { useApi, useWrite } from "../../lib/query";
import { type Notice, id } from "../../lib/api";
import { useSession } from "../auth/Session";
import { Badge, Button, Empty, ErrorBox, Heading, QueryState } from "./ui";
import { jalali } from "../../lib/locale";
export function Notifications() {
  const { role } = useSession(),
    rows = useApi<Notice[]>(role, `/${role}/notifications`),
    write = useWrite(role);
  return (
    <>
      <Heading
        title="اعلان‌ها"
        description="پیام‌ها و اطلاع‌رسانی‌های حساب شما"
      />
      {write.isError && <ErrorBox error={write.error} />}
      <QueryState query={rows}>
        {(items) =>
          items.length ? (
            items.map((n) => (
              <article
                className={"card notice " + (!n.readUtc ? "unread-notice" : "")}
                key={n.id}
              >
                <div className="row spread">
                  <Badge tone={n.readUtc ? "neutral" : "good"}>
                    {n.readUtc ? "خوانده شده" : "جدید"}
                  </Badge>
                  <small>{jalali(n.createdUtc)}</small>
                </div>
                <p>{n.message}</p>
                {!n.readUtc && (
                  <Button
                    className="secondary small"
                    busy={write.isPending}
                    onClick={() =>
                      write.mutate({
                        path: `/${role}/notifications/${id(n.id)}/read`,
                        body: {},
                      })
                    }
                  >
                    علامت‌گذاری به عنوان خوانده شده
                  </Button>
                )}
              </article>
            ))
          ) : (
            <Empty>اعلان جدیدی ندارید.</Empty>
          )
        }
      </QueryState>
    </>
  );
}
