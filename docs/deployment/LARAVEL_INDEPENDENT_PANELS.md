# PerTime Laravel/React: independent panel builds and realtime socket

این تغییر برای هم‌سطح شدن شاخه Laravel/React با نسخه اصلی است. هیچ IP، دامنه،
پرداخت، پیامک یا محیط Production واقعی فعال نشده است.

## Local engineering and isolated fixture

The combined portal remains `npm run dev` (4200). Each panel now has a distinct
React entrypoint and route graph, manifest identity, public service-worker cache,
and independent deployable output:

| Role | Dev script/port | Production artifact |
| --- | --- | --- |
| Customer | `npm run dev:customer` 4201 | `dist/customer-panel` |
| Provider | `npm run dev:provider` 4202 | `dist/provider-panel` |
| Admin | `npm run dev:admin` 4203 | `dist/admin-panel` |

From `apps/web-react`, run `npm ci`, then `npm run build:panels` (or
`npm run build:customer`, etc.). The previous combined `npm run build` still
builds `dist/`; run it before separate builds if retaining all outputs.
Unexpected other-panel hashes redirect to the intended panel's login route. The
combined portal selector is not a route of any separate build. Fixed local
Vite proxies allow only the role's operations and identity paths; the API
itself remains authoritative for role, session and tenant checks. A different
localhost port alone is **not** host-cookie isolation.

Start the active Laravel API as documented, with only a disposable local
fixture for engineering tests. The new gateway is a small standalone Node
process using the existing Node stack and pinned `ws` protocol library:

```sh
cd apps/realtime-laravel
npm ci --ignore-scripts
PERTIME_REALTIME_DEVELOPMENT=true npm start
```

By default development binds only `127.0.0.1:8081`, probes
`http://127.0.0.1:8080`, and accepts only exact configured loopback development
origins for the respective roles. For alternate ports use
`PERTIME_REALTIME_API_TARGET` on the gateway, `PERTIME_REALTIME_TARGET`
on Vite, and `PERTIME_REALTIME_ORIGINS` on the gateway; for example an
explicit local origin-to-role mapping:
`{"http://127.0.0.1:4201":["customer"],"http://localhost:4202":["provider"]}`.
Do not expose a developer fixture publicly. Admin does not subscribe to booking
sockets. When the gateway is unavailable the regular authorized API and
existing read/mutation behavior still work.

## Transport and data boundary

* The additive `booking_realtime_revisions` table contains only a role-specific
  account key and a monotonically incremented revision. Successful state changes
  update both actor-role markers inside the same Laravel transaction. Failed
  or replayed idempotent writes do not advance the marker. It is not a separate
  source of booking truth.
* The gateway performs an actual same-origin WebSocket upgrade
  (`/realtime/customer` or `/realtime/provider`), validates exact Host and
  configured Origin, fixed role and only that role's opaque HttpOnly cookie.
  No query token, join-group messages, account identifiers or private event
  payloads are accepted or emitted. The gateway calls the role-specific
  Laravel revision probe; `PanelMiddleware` validates the cookie digest,
  session expiry/revocation, active account and role for every probe. The
  internal probe is not routed by public role gateways.
* Every 2.5 seconds after the preceding check, the gateway reads the **committed**
  database marker through the authorized API. This is server-side repair and
  multi-worker fanout, **not browser polling**: browsers receive only native
  WebSocket literal `booking.changed` / reconnect `sync` invalidations.
  There is no exactly-once delivery promise, private event payload, or
  sub-second latency SLA. The authoritative scoped HTTP read model repairs
  missed signals. Bounded probe timeout, connection caps (256 globally,
  4 per role-session), heartbeat, and buffered send limits are explicit.
* An invalid/revoked credential closes with policy status immediately when
  revalidated. An unavailable backend produces no application frame until a
  successful authorization; after three consecutive transient failures the
  connection closes. Client uses bounded retry/backoff, invalidates the authorized
  role query cache on a successful change/sync, tears down on logout, and
  rechecks identity on connection closure.
* Internal state, cookies, OTP values and recipient identities are not logged.
  Neither external SMS nor push transport is invoked.

## Three independently deployable HTTPS edges

Build locally without publishing:

```sh
docker build -f infrastructure/Dockerfile.laravel-panels --build-arg PERTIME_PANEL=customer -t pertime-react-customer:candidate .
docker build -f infrastructure/Dockerfile.laravel-panels --build-arg PERTIME_PANEL=provider -t pertime-react-provider:candidate .
docker build -f infrastructure/Dockerfile.laravel-panels --build-arg PERTIME_PANEL=admin -t pertime-react-admin:candidate .
docker build -f infrastructure/Dockerfile.laravel-realtime -t pertime-laravel-realtime:candidate .
```

`infrastructure/compose.laravel-panels.yaml` describes operator-controlled
placement on three **already assigned different IPs**, binding each IP's
port 443 separately. Separate physical hosts can run the appropriate role image
with the same settings. The role is baked at image build time. Never use example
domains as real addresses. Use the actual authorized infrastructure
and certificate SANs; mount each protected public certificate/key and the two
upstream CA certificates read-only. Each non-root edge pins the intended panel
header and has exact allowlists for role operations, appropriate login and
registration, and only its role's socket. Unknown hosts, explicit foreign
Origin, other panel paths, direct revision probe and missing resources fail
closed. The upstream public authority is not trusted from arbitrary client
forwarding headers. Both API and gateway upstream connections require
certificate verification and the configured TLS name; no downgrade is offered.

Production requires the operator-owned private Laravel HTTPS authority and
central PostgreSQL, plus a private HTTPS gateway listener with
`PERTIME_REALTIME_TLS_CERT` / `PERTIME_REALTIME_TLS_KEY`,
`PERTIME_REALTIME_API_TARGET=https://<private-api-authority>`,
`NODE_EXTRA_CA_CERTS` if a private API CA is used, and one exact HTTPS
origin per role in `PERTIME_REALTIME_ORIGINS`; e.g.
`{"https://customer.example.invalid":["customer"],"https://provider.example.invalid":["provider"]}`
(these domains are placeholders). Production refuses plain HTTP upstream,
non-HTTPS origins, absent TLS and combined multi-role origins. Keep gateway
and Laravel backend reachable **only** by approved private peers/edge network,
and PostgreSQL unexposed. Existing source-IP rate limits remain fail-closed
behind a proxy; validate exact trusted peers and edge rate limits with the
operator before exposure instead of enabling wildcard proxy trust. Cookies
retain validated role, host-only scope, Secure / HttpOnly / SameSite=Strict;
never share cookie domain across the panels.

## Verification

`apps/realtime-laravel/run-acceptance.sh` uses only disposable isolated
synthetic SQLite credentials/DB, then native WebSocket and independent built
browser acceptance. Build all role artifacts and install Chromium first.
Node gateway protocol tests run with `npm test`.
The GitHub workflow `laravel-react-panels.yml` additionally validates three
independently built non-root TLS edge images with synthetic upstream TLS, distinct
loopback IPs, host-only cookie isolation and upgrade. No live deployment is
implied. Actual production infrastructure, CA, IP, physical devices, performance
and distributed availability remain operator validation gates.
