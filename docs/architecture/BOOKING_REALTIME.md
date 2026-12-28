# Booking read-model invalidation over secure WebSockets

Booking lifecycle transitions are already serialized by the booking domain and database.
The committed transaction now also appends its role-scoped durable notification(s).
The customer receives accepted/rejected/cancelled/rescheduled status notices; the owner
receives creation/status notices. The customer's own successful create response is the
confirmation for creation. No SMS, push provider, new external service or schema change
is introduced by this feature.

## Boundaries

* Operations domain: `BookingNotification` owns the lifecycle vocabulary and roles.
* Operations persistence: BookingEngine records the audit event and notices atomically,
  returning an internal recipient pair only on a changed, committed transaction. In
  SQLite the same invariant applies to the isolated local workspace.
* Host transport: `BookingRealtimeBus` coalesces one in-memory invalidation per
  subscriber; the endpoint publishes only after commit. Repeated idempotent status
  mutations produce neither a new audit event nor a hint.
* Angular application: `BookingRealtime.subscribe(role, callback)` keeps one native
  WebSocket per role per page, reference counts consumers, backoffs on failures and
  reloads the authorized read model on reconnect. Booking list, notifications, customer
  dashboard and header can share it. No client mutation is performed by the socket.

## Where users can verify the socket

- Customer `/#/customer/appointments`: booking list status, including approve,
  reject, cancel and reschedule by the owning provider.
- Provider `/#/provider/requests`: incoming requests and state changes
  including customer cancellation and rescheduling.
- Customer `/#/customer/home`: recent seven-day appointment list.
- Customer and Provider `/#/{role}/notifications`: durable role-specific inbox.
- Branded page header: unread dot is reloaded on socket invalidation.

Keep the customer and provider panels signed in simultaneously and open the
browser DevTools Network → WS tab. The respective same-origin `/api/v1/realtime/customer`
and `/api/v1/realtime/provider` requests upgrade; after committing a real booking
change, the socket carries a literal `booking.changed` followed by ordinary
authorized HTTP reads. The socket payload is deliberately not the booking object.
No admin socket or unrestricted broadcast is enabled. Customer-origin membership
requests and decisions, including active consent revocation, publish
`membership.changed` only after a changed transaction commits. The same role-
and account-specific channel updates the customer public profile/Explore,
provider/customer relationship lists and both notification inboxes/header dots
without a manual reload. The socket carries no identifying data; ordinary scoped
API reads remain authoritative. Replayed decisions don't emit another hint.
Periodic sync reconciles missed hints without clearing unchanged Explore pages.

## Security / deployment contract

The fixed `wss://<panel-host>/api/v1/realtime/customer` or `.../provider` path selects
that role's host-only HttpOnly/Secure cookie. The validated account and role must match;
an anonymous or wrong-role request never upgrades. The exact HTTPS Origin must match
the browser-facing Host, no CORS or wildcard origin. There are no join-group methods, no
client-supplied recipient/business IDs, no URL token and no notification/user data in
socket frames: only literal `booking.changed`, `membership.changed` and periodic `sync` invalidations.
Both ordinary API reads and writes keep their existing authorization/tenant scopes.
The server revalidates the live PostgreSQL session/role immediately before sending,
and at least every 25 seconds while idle. SQLite acceptance closes the exact signed-out
cookie connection and honors the cookie's absolute expiry; it remains a local fixture.
Each role/account has at most eight simultaneous subscribers, process-wide limit 1,024;
slow readers have a one-item coalescing queue and a five-second send bound.

All three separate panel proxies must preserve public Host/Origin and use TLS-verified
central API forwarding with WebSocket upgrades enabled on /api/. Do not log cookie or
session data. Do not route a panel to another role's socket. The existing all-in-one
HTTPS shell remains supported. Local plain-HTTP engineering workspace is intentionally
not a socket transport.

Immediate notification currently uses the central API process-local bus. The periodic
25-second sync and reconnect read model repair missed hints (including multi-process
requests or restarts). Multiple replicas needing immediate distributed fanout require
an approved shared backplane or a transactional-outbox consumer. Thus no exactly-once
socket delivery or production throughput SLA is claimed. Correctness is always the
persisted read model, not the ephemeral message.

Hosted acceptance exercises isolated real PostgreSQL through the Angular HTTPS
development proxy, and isolated SQLite via its actual API. It checks customer/provider
updates without refresh, reloading after a reconnect, both durable status inboxes,
foreign/anonymous/wrong-role/cross-origin requests, duplicate transition and logout.
No production server or live notification transport is involved.
