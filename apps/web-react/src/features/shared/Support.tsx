import { useState, useRef } from "react";
import { operations, id } from "../../lib/api";
import { useApi, useWrite } from "../../lib/query";
import { useSession } from "../auth/Session";
import {
  Badge,
  Button,
  Empty,
  ErrorBox,
  Field,
  Heading,
  QueryState,
} from "./ui";
import { fa, jalali } from "../../lib/locale";
interface Ticket {
  id: string;
  subject: string;
  status: string;
  requesterRole: string;
  createdUtc: string;
  updatedUtc: string;
}
interface Message {
  id: string;
  actorRole: string;
  body: string;
  createdUtc: string;
}
interface Detail {
  ticket: Ticket;
  messages: Message[];
}
const labels: Record<string, string> = {
  open: "باز",
  in_progress: "در حال بررسی",
  resolved: "حل‌شده",
  closed: "بسته",
};
export function Support() {
  const { role } = useSession(),
    base = `/${role}/support`,
    [ticket, setTicket] = useState(""),
    [page, setPage] = useState(1),
    [subject, setSubject] = useState(""),
    [body, setBody] = useState(""),
    [reply, setReply] = useState(""),
    [busy, setBusy] = useState(false),
    [error, setError] = useState<unknown>(null),
    createKey = useRef<string | null>(null),
    replyKey = useRef<string | null>(null),
    write = useWrite(role),
    rows = useApi<Ticket[]>(role, base + `?page=${page}&size=50`),
    detail = useApi<Detail>(
      role,
      base + `/${id(ticket)}?page=1&size=100`,
      !!ticket,
    );
  async function create() {
    if (busy) return;
    setBusy(true);
    setError(null);
    createKey.current ??= crypto.randomUUID();
    try {
      const result = await operations.post<{ id: string }>(role, base, {
        requestId: createKey.current,
        subject: subject.trim(),
        body: body.trim(),
      });
      createKey.current = null;
      setSubject("");
      setBody("");
      setTicket(result.id);
      void rows.refetch();
    } catch (e) {
      setError(e);
    } finally {
      setBusy(false);
    }
  }
  return (
    <>
      <Heading
        title="پشتیبانی پرتایم"
        description="درخواست خود را با پشتیبانی مرکزی در میان بگذارید."
      />
      {role !== "admin" && (
        <form
          className="card form-stack"
          onSubmit={(e) => {
            e.preventDefault();
            void create();
          }}
        >
          <h2>ایجاد تیکت</h2>
          <Field label="موضوع">
            <input
              required
              maxLength={150}
              value={subject}
              onChange={(e) => {
                setSubject(e.target.value);
                createKey.current = null;
              }}
            />
          </Field>
          <Field label="شرح درخواست">
            <textarea
              required
              maxLength={4000}
              rows={4}
              value={body}
              onChange={(e) => {
                setBody(e.target.value);
                createKey.current = null;
              }}
            />
          </Field>
          <Button
            busy={busy}
            type="submit"
            disabled={!subject.trim() || !body.trim()}
          >
            ثبت تیکت
          </Button>
        </form>
      )}
      {error !== null && <ErrorBox error={error} />}
      <QueryState query={rows}>
        {(items) => (
          <>
            <h2>تیکت‌ها</h2>
            {items.length ? (
              items.map((t) => (
                <button
                  className="choice row spread"
                  key={t.id}
                  onClick={() => {
                    setTicket(t.id);
                    setReply("");
                    replyKey.current = null;
                  }}
                >
                  <span>{t.subject}</span>
                  <Badge>{labels[t.status] || t.status}</Badge>
                </button>
              ))
            ) : (
              <Empty />
            )}
            <div className="row spread">
              <Button
                className="secondary"
                disabled={page <= 1}
                onClick={() => setPage(page - 1)}
              >
                قبلی
              </Button>
              <span>{fa(page)}</span>
              <Button
                className="secondary"
                disabled={items.length < 50}
                onClick={() => setPage(page + 1)}
              >
                بعدی
              </Button>
            </div>
          </>
        )}
      </QueryState>
      {ticket && (
        <QueryState query={detail}>
          {(d) => (
            <section className="card form-stack">
              <div className="row spread">
                <h2>{d.ticket.subject}</h2>
                <Badge>{labels[d.ticket.status] || d.ticket.status}</Badge>
              </div>
              {d.messages.map((m) => (
                <div
                  className={
                    "support-message " + (m.actorRole === role ? "own" : "")
                  }
                  key={m.id}
                >
                  <strong>
                    {m.actorRole === "admin" ? "پشتیبانی" : "کاربر"}
                  </strong>
                  <p>{m.body}</p>
                  <small>{jalali(m.createdUtc)}</small>
                </div>
              ))}
              {d.ticket.status !== "closed" && (
                <>
                  <Field label="پاسخ">
                    <textarea
                      rows={3}
                      value={reply}
                      onChange={(e) => {
                        setReply(e.target.value);
                        replyKey.current = null;
                      }}
                    />
                  </Field>
                  <Button
                    busy={write.isPending}
                    disabled={!reply.trim()}
                    onClick={() => {
                      replyKey.current ??= crypto.randomUUID();
                      write.mutate(
                        {
                          path: base + `/${id(ticket)}/messages`,
                          body: {
                            requestId: replyKey.current,
                            body: reply.trim(),
                          },
                        },
                        {
                          onSuccess: () => {
                            setReply("");
                            replyKey.current = null;
                          },
                        },
                      );
                    }}
                  >
                    ارسال پاسخ
                  </Button>
                  {role === "admin" && (
                    <div className="row wrap">
                      {["in_progress", "resolved", "closed"].map((state) => (
                        <Button
                          className="secondary"
                          key={state}
                          busy={write.isPending}
                          onClick={() =>
                            write.mutate({
                              path: base + `/${id(ticket)}/status`,
                              body: { state },
                            })
                          }
                        >
                          {labels[state]}
                        </Button>
                      ))}
                    </div>
                  )}
                </>
              )}
              {write.isError && <ErrorBox error={write.error} />}
            </section>
          )}
        </QueryState>
      )}
    </>
  );
}
