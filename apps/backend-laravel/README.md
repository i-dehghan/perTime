# PerTime | Laravel API

The Laravel 13 application is the API implementation on the separate
`feature/laravel-react-integration` migration branch. It does not import or
overwrite the original .NET application's SQLite or PostgreSQL database.
React is the API consumer. This directory has no bundled frontend.

## Local development (Windows, Linux, macOS)

Required: PHP 8.4 with PDO SQLite/PGSQL, Intl, Mbstring, XML, Curl, OpenSSL, GD; Composer
2; Node.js is needed only for the separate React app. Dependencies are locked
in `composer.lock`. From this directory:

```sh
composer setup
php artisan pertime:admin iman
php artisan serve --host=127.0.0.1 --port=8080
```

The optional `php artisan db:seed --class=DevelopmentSeeder` fixture seeder requires `PERTIME_LOCAL_TEST_AUTH=true` on a disposable environment without any real OTP credentials. Never enter fixture numbers in the live SMS flow. It creates fictional, valid-format test identities on a
**new isolated SQLite database** only; it never sends SMS, overwrites an
existing account, or creates customer consent for real data. Customer
`09000004001` and provider `09000005001` are example fixture identities.
Admin creation prompts for a private password (minimum 12 characters);
there is no checked-in administrator password. Use the same username only
when creating the account for the first time.

For the scheduled internal workers run `php artisan schedule:work` in
another terminal; no worker sends real SMS unless an explicitly enabled
and configured transport is invoked.

Set `APP_ENV=production`, `APP_DEBUG=false`, use a secret `APP_KEY`,
configure HTTPS and use PostgreSQL in non-local deployments.
`PERTIME_LOCAL_TEST_AUTH` **must be false** outside local loopback usage.
Database files and secret .env files are ignored by Git.

## Request contract

- Base `/api/v1`; API is JSON except authenticated business image upload
  and response.
- Role-separated `pertime_customer`, `pertime_provider`, `pertime_admin`
  HttpOnly, SameSite=Strict, 24-hour opaque session cookies. Production
  always sets Secure; only token digests are stored in the database.
- `X-PerTime-Panel: customer|provider|admin` chooses the preferred panel,
  not access permissions. Route middleware independently proves role.
- Every write requires `X-PerTime-Identity: 1` and rejects cross-site
  origins. Use a same-origin frontend proxy; cross-origin credentials are
  not required. Authentication and private responses are no-store.
- IDs are strings in responses. Date values are Gregorian ISO dates;
  time-of-day values are `HH:mm` in Asia/Tehran, weekday 0 is Saturday.
  The React client formats dates in Jalali/Persian.
- HTTP 401 unauthenticated, 403 role/origin violation, 404 inaccessible
  resource, 409 conflict, 422 invalid payload, 429 throttled, 503 genuine
  unavailable dependency. No dummy financial success.

### Identity

| Method | Path (after /api/v1/identity) | Input |
|---|---|---|
| GET | /access-mode | — |
| POST | /mobile-format | mobile |
| POST | /otp/request | mobile, role |
| POST | /otp/verify | mobile, role, challengeId, code |
| POST | /customer/register or /provider/register | mobile, role, challengeId, code, displayName |
| POST | /admin/login | username, password |
| GET | /me | role header |
| POST | /logout | role header |

OTP is four decimal digits including leading zeros, HMAC-protected, expires
in five minutes, permits five attempts, and is one-use with a 60-second
resend cooldown. Live OTP never returns the code, including on local SQLite, and
React never auto-populates a live code. Users manually type the four digits
received via SMS. In explicitly enabled disposable loopback fixture mode with
real OTP disabled, the backend generates a code and React prefills the
verification field; confirm is still required. The fixture code is never
returned in live or non-loopback environments. Existing ignored `.env` files
may need the local-only flags changed; fresh setup has the local fixture enabled.
Live login does not infer a new role from a requested login. Verified explicit
customer/provider registration cannot grant admin.

For local real OTP place the privately supplied, ignored
`.pertime-sms.local.json` in the repository root (beside AGENTS.md).
The same configuration is used by both framework variants. File schema:
`{"otp":{"enabled":true,"apiKey":"<private>","mode":"send","template":"","sender":"","signingKey":"<64+ random characters>"}}`.
The file is read only in APP_ENV local **and** with `PERTIME_KAVENEGAR_OTP_ENABLED=true`. Restart the API after changing it;
if configuration was cached, run `php artisan config:clear` before restarting.
Real OTP wins over any old local fixture flag and restores normal throttles
and cooldown. A malformed private file fails closed.

Standard Kavenegar `sms/send.json/` is the default transport; absent sender
uses the provider account's default sender. To use an approved four-digit
VerifyLookup template, explicitly set mode to `verify` and provide its name.
For approved non-local deployments provide `PERTIME_KAVENEGAR_API_KEY`,
`PERTIME_KAVENEGAR_OTP_MODE` (send or verify),
`PERTIME_KAVENEGAR_OTP_SENDER` (optional), `PERTIME_KAVENEGAR_TEMPLATE`
(required for verify), independent high-entropy `PERTIME_OTP_KEY`
(32+ characters), and `PERTIME_KAVENEGAR_OTP_ENABLED=true`. No fallback or
retry occurs after an unknown or rejected transport result; neither OTP nor
transport response is logged. A rejected request returns a generic 503
and invalidates its challenge. Provider account restrictions must be resolved
with Kavenegar before real delivery can succeed.

### Core operation modules

Paths below share `/api/v1/operations`. A `{businessId}` is always checked
against the authenticated role and owner/consented customer membership.

| Module | Operations |
|---|---|
| Customer catalog | GET /customer/explore (size, afterId, afterMember, query, category, savedOnly); GET /customer/businesses; POST /customer/businesses/{businessId}/saved; GET .../photo |
| Provider catalog | GET /provider/categories; GET /provider/businesses; POST /provider/businesses/profile (id optional, requestId optional UUID); GET /provider/businesses/{businessId}/profile; POST .../category; GET/POST .../services; GET .../service-catalog; POST .../services/{serviceId}; POST .../services/{serviceId}/active; GET .../customers; GET/POST .../photo |
| Membership | GET/POST /provider/businesses/{businessId}/relationships (POST mobile); POST .../relationships/qr/issue; GET /customer/relationships; POST /customer/relationships/{id}/decision (state granted/rejected/revoked); POST /customer/relationships/qr/redeem (code) |
| Check-in | POST /customer/businesses/{businessId}/check-in/issue; POST /provider/businesses/{businessId}/check-in/redeem (code) |
| Scheduling | GET/POST /provider/businesses/{businessId}/work-schedule (7 days, holidays, slotMinutes); POST .../booking-capacity |
| Booking | GET /customer/businesses/{businessId}/booking-options; GET .../booking-availability (date, slots=true, exclude optional booking); GET/POST .../bookings (serviceId,date,start,end); POST .../bookings/{id}/reschedule (date,start,end), /cancel; GET /provider/businesses/{businessId}/bookings; POST .../bookings/{id}/status (accepted/rejected/cancelled) |
| Capacity | GET/POST /customer/businesses/{businessId}/capacity-watches (serviceId,date,start,end); POST .../capacity-watches/{id}/stop |

Member-first discovery is keyset-paginated. Non-member results omit
addresses, photo availability, and private history. Membership invitations
are digest-only, 2-minute single-use codes that create a pending request,
never a granted relationship. Check-in uses a separate code prefix, scope
and validation. Consent decisions are auditable and notify both parties in
the same committed transaction. Booking enforces exact slots, breaks,
holidays, capacity and cross-business overlap on the server. Schedule edits
may change duration but cannot strand existing future bookings. One-shot
capacity watches only notify; they never reserve a slot.

## Architecture and verification

Feature-oriented modules under `app/Modules` keep transport controllers
thin and application/transaction logic close to the use case.
Eloquent account/session models and dedicated query-builder projections
avoid exposing database entities directly. SQL transactions and row-level
locks serialize competing operations in PostgreSQL; SQLite uses IMMEDIATE
transactions and a bounded busy timeout. Foreign keys, unique constraints
and indexes provide persistence invariants. Development fixtures live in a
separate seeder, not the application startup or product routes.

```sh
composer audit
php artisan test
php artisan route:list --path=api
```

Do not claim production migration, real SMS or real payment testing based on
the local/fake-provider tests. Consult the branch's PROJECT_STATE and ADRs
for whole-product migration scope, outstanding integration/hardening and
exact verification results.
