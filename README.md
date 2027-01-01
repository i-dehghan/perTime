# PerTime | پرتایم

Recurring services, customers, business schedules, bookings, reminders and operations.
Angular PWA and ASP.NET Core/.NET 10; Persian RTL and Jalali dates.

## Three panels
- Customer: `/#/customer`
- Business: `/#/provider`
- Administration: `/#/admin`

The independent customer, provider and admin frontend builds and HTTPS gateway
configuration are documented in [independent panel deployment](docs/deployment/INDEPENDENT_PANELS.md).
The combined development root portal still links to three panels. The product uses `/api/v1/identity` and
`/api/v1/operations` against PostgreSQL. The old SQLite workspace route is
only an explicit local engineering fixture, excluded from Release.

## Backend architecture

The executable `Hosts/PerTime.Api` contains only the composition entrypoint.
Independent Domain/Application projects and feature-organized HTTP, delivery,
PostgreSQL and local SQLite adapters enforce the dependency direction through
.NET project references. The production package cannot load the local
workspace assembly. See [the architecture decision](docs/adr/0005-executable-host-and-assembly-boundaries.md).

## Run locally

Use the SDK pinned by `global.json` and Node pinned by `.nvmrc`.
The owner's temporary local acceptance mode uses a separate **SQLite** database
without Docker or PostgreSQL installation. From the repository root:

```sh
dotnet run --project apps/backend/src/Hosts/PerTime.Api
```

Visual Studio's default `PerTime.Api` profile does the same. In Development it
automatically creates/reuses an isolated SQLite file, populates synthetic
businesses and accounts once. The normal local launch generates a four-digit OTP
on the server, fills the verification field in Angular, and requires the user to
confirm the code; no Kavenegar request or API key is needed. It preserves password admin sign-in. Account IDs are unique by mobile; customer
history and bookings use the scoped granted relationships, and providers
only access their own businesses. The default HTTPS API origin is
`https://localhost:8443`. No manual PowerShell variables or container needed.
The local launch profiles explicitly enable isolated OTP, disable external OTP SMS, and do not read the private SMS file. Generated codes are role-bound, expire after five minutes, and remain single-use with a five-attempt limit. The code only exists in Angular memory until displayed; no browser storage or URL contains it. Live OTP never returns a code and still requires proper provider configuration, throttling and manual entry. The three panels each receive an independent Secure, HttpOnly
24-hour cookie. Reopening the login page while signed in reopens that panel;
signing out of one panel does not sign out the other two. Production
PostgreSQL OTP rate limits remain unchanged. After upgrading from beta.15,
sign in once to establish the new per-panel session cookies.

The enhanced local-only acceptance fixture adds Persian-named customers,
14 registered businesses, existing synthetic memberships, pending invitations,
visits and appointments once without resetting existing data. See
[local synthetic fixture sign-ins and details](docs/testing/LOCAL_EXPANDED_FIXTURES.md).

### Private local appointment scenario

For the owner-requested barber and oil-maintenance scenario, put the private
`pertime.local-scenario.json` in `apps/backend/src/Hosts/PerTime.Api/` and
restart the usual Development API. It is intentionally excluded from Git,
Docker and build/publish output. The file is supplied privately to the operator;
do not commit real phone numbers. Example shape (fictional numbers only):

```json
{"customer":{"mobile":"09000003990","firstName":"علی","lastName":"رضایی"},"barber":{"mobile":"09000003991","firstName":"مهدی","lastName":"حسینی"},"autoMaintenance":{"mobile":"09000003992","firstName":"رضا","lastName":"مرادی"}}
```

The SQLite-only import runs once per local database, adds the two businesses,
their distinct services, seven-day schedules (10:00–19:00 and 10:00–20:00),
illustrative shop JPEGs persisted in SQLite, and pending relationship invitations
for the configured customer. Accept both invitations in the customer panel,
then open either business and book a service. The provider can also open its relationship
page and issue a two-minute one-use membership QR; the signed-in customer scans
it or enters the code in their relationship page, submits the request, then
separately confirms or rejects consent. This is distinct from customer check-in. Vehicle model and mileage are
required for new oil-maintenance visit records; optional year, oil grade,
next-service mileage and technical notes are configurable category fields.
Existing records, visit snapshots, working hours, profile photos and explicit
consent decisions are not overwritten. The illustrative covers and names do
not represent verified real businesses. Actual SMS and payments are disabled
in this path. No PostgreSQL migration or production data import is involved.

### Local business, notifications and appointments

In the admin panel, create the category (for example a supermarket) under
**Categories**, follow its **Fields** link to define required/optional fields,
then register a business under **Businesses**. The intended owner must first
verify a provider login in this local environment (an existing established
provider also qualifies). The administrator cannot transfer ownership or
silently create another person's account. A business owner can add a service
and deactivate or reactivate existing services; new booking/visit choices
exclude inactive services while existing history and appointments remain.
The status column conveys registration completeness, not the category.

Accepting/rejecting/revoking membership creates a durable internal notification
for the business and the customer. Existing accepted relationships are recovered
without duplicate notices; the visible navigation refreshes unread counts.
No real SMS is sent. After selecting a date and service, choose one available
start-time button using Persian clock labels. PerTime generates full slots from
the business working hours and appointment duration (5–240 minutes, default 60);
there are no editable start/end fields. The server rechecks the selected slot on
submission.
The customer business explorer lists granted memberships first, then other registered
businesses, loading additional pages on scroll with skeleton and retry states.
Nonmember cards show only discovery metadata; photos, details, history, booking
and customer settings remain consent-scoped. Logout is last in both profile menus.

Local check-in generates a business-bound one-use QR/passcode that expires
after two minutes, is stored only as a digest, and can be redeemed by that
business through scanning or manual entry while customer consent remains active.

### First visit to each panel

The **Getting started** card on each dashboard offers steps with direct links.
It can be dismissed independently for each panel on the current browser and
reopened from the dashboard without modifying any business or customer records.

New provider: **Business profile → Category → Services → Work schedule → Invite
customers**. A customer accepts the invitation in their own panel before using
the business, booking a free time, or showing a check-in code.

In the local SQLite catalog, a **category** is the business type (barber);
a **service** is something bookable (groom haircut); a **visit field** records a
detail for that service (hairstyle). Administrators manage category-wide fields
and owners can add optional service fields without changing the historical
visit snapshot. To change a business category, first deactivate incompatible
active offerings explicitly. Previous appointments and history remain intact.

### Local business membership
A provider opens **Request customer membership** on their dashboard or the
client list, selects their own business and submits the customer's mobile.
The customer signs in using that mobile and opens **Membership and relationship
requests** from their business directory or profile. Acceptance adds the business
to their list and enables scoped services/visits; rejection or revocation blocks
access without deleting the relationship or historical records. Previously entered client names are retained when a customer grants consent. Pending requests
reveal only a masked phone to the provider, never actual account/profile data.
The local SQLite workflow does not send SMS. Production PostgreSQL uses the
same approved explicit-consent policy. New visits choose a service from the
business itself; category and custom fields are derived from that service.

The temporary SQLite host covers the connected local catalog, business/client
management, service history, reminders, scheduling, bookings and admin records.
Production-only PostgreSQL modules (including live payment, SMS wallet and
central support) remain in the full PostgreSQL host rather than redirecting
to fabricated data. The separate `PerTime.PostgresAcceptance` launch profile
retains the comprehensive PostgreSQL acceptance path (requires local PostgreSQL
or a running local Docker Desktop). Both acceptance profiles are development
only and are unavailable in the compiled product Release.

In PostgreSQL, the central administrator's **گزارش مالی و پیامک** page
(`/admin/financial-report`) shows exact verified wallet funding and paid
subscription receipts by gateway, current ledger balance and unresolved SMS
reservations, settled SMS ledger charges, and paged attempt states. Use 7/30/90
Tehran calendar-day ranges; CSV exports the selected summary. Sandbox gateway
receipts are explicitly labeled. Wallet funding is not revenue, provider
acceptance does not establish handset delivery, and the tariff/ledger charge is
not the external carrier cost or profit. No financial values are invented in SQLite.

The current customer/provider mobile styling references the owner-supplied
`Provider.pdf` and `end user.pdf` Figma canvas exports; see
[the visual alignment inventory](design/figma-mapping/STEP-48L-PDF-ACCEPTANCE.md).
The product keeps real data and the approved four-digit verification flow
instead of reproducing reference-only sample content.

To run Angular separately for live development, leave the backend running and
if using a non-default API port only, set the proxy target to its actual **HTTPS origin** (no /api suffix). The
browser uses the frontend origin, and Angular forwards every API and health
request to the selected backend. Secure cookies and OTP verification require
HTTPS, so the Angular server uses HTTPS by default.

Default, using PowerShell or Bash (no variables):

```sh
cd apps/web
npm ci
npm start
```

Bash:

```bash
cd apps/web
npm ci
PERTIME_API_TARGET=https://localhost:8443 npm start
```

Open `https://localhost:4200/`; check
`https://localhost:4200/api/v1/identity/access-mode` (HTTP 200 JSON from
the backend). If the endpoint is still 404 directly at the backend, update
the branch and ensure the legacy workspace is off
(`Demo__Enabled=false`, `Workspace__Enabled=false`). Trust the local
development certificates; the proxy permits self-signed loopback certificates
only. Do not hardcode a cross-origin API URL into Angular code.

The old SQLite workspace remains a separately opted-in local engineering
fixture; it does not expose product identity routes and cannot authenticate
the current product UI. Do not use it as the acceptance server.

## Verification
```sh
dotnet run --no-build --project apps/backend/tests/PerTime.Identity.Checks
(cd apps/web && node --test tests/preview-models.test.mjs)
```
Run `apps/backend/tests/workspace-step24.py` through `workspace-step30.py` against
a fresh, disposable local workspace. They seed synthetic data and assert permissions,
persistence, due-date calculation, scheduling, booking concurrency, notifications and
admin management. Use a fresh data directory for tests of default settings.

With Playwright and a Chromium executable, run the connected browser acceptance:

```sh
python apps/backend/tests/admin-browser.py --chromium /path/to/chromium
python apps/backend/tests/portal-browser.py --chromium /path/to/chromium
```

The previous static design-only browser audit describes historical UI reference
routes and is not the release acceptance harness. Deployment tooling and Docker
are deferred to the approved infrastructure phase. Flutter remains paused.

See `PROJECT_STATE.md`, `ROADMAP.md`, `CHANGELOG.md` and `AGENTS.md`.

## PostgreSQL operations foundation
The production domain models and additive migrations are in
`PerTime.Operations.Postgres`. Use a disposable PostgreSQL database for local
migration checks; see [database documentation](docs/database/OPERATIONS_POSTGRES.md).
No production database is migrated automatically and no real authentication
provider is enabled by these migrations.

### Central business administration
On the PostgreSQL-backed site the administrator can register a business under
an existing verified provider account, select its actual service category,
edit business metadata, and open the category's field definitions. The
provider can then configure services and operating hours. The owner cannot be
changed using this form. Incompatible active services must be explicitly
deactivated before changing the category; existing visits and bookings are
preserved. The list shows masked owner mobile, category, actual active service
count and registration status separately.

Providers can edit an active offered service's recurrence interval and, unless
it has a booking history, its name. Optional text, number or select fields are
scoped to that service; category fields are still controlled centrally.
Activation changes affect new visits only. An administrator's same-label
category field takes precedence over an optional provider field in future
visits. Historical labels, values, field options and original recurrence
intervals are preserved. PostgreSQL uses additive field/snapshot tables and
requires the normal explicitly authorized operations migration before use.


## Identity and authentication
The production-shaped host exposes `/api/v1/identity/otp/request`, `/otp/verify`,
`/me` and `/logout` under the identity namespace. Use HTTPS and the same origin;
OTP writes require `X-PerTime-Identity: 1`. The OTP API returns 503 when delivery
is not registered. Do not configure real delivery before the approved SMS stage.
Supply `Identity__OtpKey` through secret configuration, not checked-in files.

Customer, provider and admin sessions coexist in separate secure, host-only
cookies. Angular sends `X-PerTime-Panel` for identity requests; API clients
should specify the panel for profile and logout when signed into several
panels. This header selects a session, not a permission. Existing valid
single-session cookies remain usable until their normal expiration or
explicit replacement/logout.

Run the independent HTTPS authentication regression suite against a fresh disposable
loopback database named `pertime_test_*`:

```sh
# Set PERTIME_AUTH_TEST_CONNECTION and a separate PERTIME_AUTH_SANDBOX_TEST_CONNECTION (pertime_sandbox_* loopback DB) securely.
dotnet run --no-build --project apps/backend/tests/PerTime.Authentication.Checks
```

The test uses an in-memory delivery adapter scoped to the test process and never
sends an SMS. It exercises real PostgreSQL-backed operations, consent and role boundaries.

## Internal reminders
After applying Operations migrations in an authorized environment, the internal
worker can be explicitly enabled with `Operations__InternalReminderWorkerEnabled=true`
and `Operations__InternalReminderIntervalSeconds` (30–86400). Default is disabled.
It writes only internal PostgreSQL notifications for enabled, consented recurring
preferences, using unique source keys for retry/concurrent deduplication. Never
configure an external SMS provider until separately approved.

## Kavenegar SMS integration
The Kavenegar adapter is disabled by default. Once live activation is separately
approved, set the API key through a secret manager or external environment
configuration `Kavenegar__ApiKey` and provide an approved VerifyLookup pattern
as `Kavenegar__OtpTemplate`. The real OTP sender is explicitly enabled by
`Kavenegar__OtpEnabled=true`. `Kavenegar__Sender` configures the SMS reminder
transport (not yet enabled as a background sender). Never put the key in source,
URLs in logs, issue reports, sample configuration, or telemetry. The provider API
uses the key in the URL path, so exclude/redact that outbound destination from
exported traces. No real messages have been sent by the development checks.
See the [official SDK documentation](https://github.com/kavenegar/kavenegar-dotnet).

## Full release regression (isolated PostgreSQL + Chromium)

Run on an explicitly disposable loopback PostgreSQL instance; never point this
at customer or production data. Prerequisites: pinned .NET SDK and Node, npm,
PostgreSQL client tools, Python Playwright, Chromium, and OpenSSL. Configure the
test role/password securely through the environment:

```sh
export PERTIME_ALLOW_DISPOSABLE_DATABASES=1
export PGPORT=55432 PGUSER=pertime_test
# Set PGPASSWORD securely outside source control.
export PERTIME_CHROMIUM=/path/to/chromium
bash apps/backend/tests/verify-release.sh
```

The runner creates uniquely named synthetic identity, operations, authentication
and empty readiness/bootstrap databases. It performs locked restore, backend and frontend builds, PostgreSQL OTP
and operations integrity/concurrency tests, HTTPS roles and user journeys, both
timezone runs of the frontend model tests, and five real Chromium suites:
customer/provider dashboard, central admin, visit/history, PWA offline/reconnect,
and provider onboarding, plus the release dependency graph and operator-only initial admin drill. It retains the disposable databases for inspection
without dropping or deleting data, and stores synthetic screenshots in
`PERTIME_TEST_ARTIFACTS` (or its default temporary directory). External SMS and
payment are never activated by the suite. A real failure exits nonzero; no
unsupported or unexecuted suite is treated as passed.

## Release container and CI

See [release infrastructure](docs/deployment/RELEASE_INFRASTRUCTURE.md) for the
pinned multi-stage image, separate release Compose configuration, explicit
migration jobs, HTTPS certificate and secret configuration. No images are
published and no production environment is deployed automatically.

The current technical candidate and outstanding go/no-go items are documented in
[release checklist](docs/deployment/RELEASE_GATE.md).


## Local populated product acceptance

For the owner-requested self-contained PostgreSQL acceptance setup, see
[the beta package instructions](docs/deployment/BETA_PACKAGE.md).
Use only a dedicated loopback `pertime_sandbox_*` database. The regular
production login remains OTP-based and no test credential is embedded.

### Real local SMS authorization

The private ignored repository-root `.pertime-sms.local.json` has an `otp`
object containing `enabled`, `apiKey`, `mode` (default `send`), optional
`template` and `sender`, and an independent 64+ character random
`signingKey`. Do not commit the file or send it to CI. The default Development launch now deliberately ignores this file. For authorized
live local SMS only, explicitly change the private local launch configuration
to disable `LocalAcceptance__TestOtpEnabled` and enable
`Kavenegar__OtpEnabled`, then install the private file and restart. In live mode
the verification page starts empty and the user enters the SMS code.
An enabled provider with incorrect allowlisted source IP, credentials or sender
fails closed, with no automatic retry/fallback. VerifyLookup is available only
when explicitly configured with an approved template. Production PostgreSQL
continues using explicit environment configuration (Kavenegar__OtpEnabled,
Kavenegar__ApiKey, Kavenegar__OtpMode, Kavenegar__OtpTemplate for verify mode,
optional Kavenegar__Sender, Identity__OtpKey as Base64). No repository file is
read in Production. The legacy automatic Docker/PostgreSQL acceptance launcher
is fixture-only; its Development launch profile explicitly sets LocalAcceptance__TestOtpEnabled=true.

### Business location map (OpenStreetMap)

OpenStreetMap standard raster tiles are the active provider; neither a Neshan
key nor Leaflet is required. The existing lightweight renderer keeps Persian
controls, pan/zoom, city presets, click-to-pick, saved coordinates and manual
coordinate entry. Providers save an optional location in their existing
business profile; a customer with granted membership sees the saved pin in
business details. A missing or invalid location never becomes a fabricated
business marker. Public Explore still omits address and coordinates.

Maps load only after the visitor chooses to open them. The browser requests
visible HTTPS tiles, respects normal HTTP cache headers and sends the origin
referer. Attribution and the map-error link stay visible; no geolocation,
prefetching, offline tile packs, proxy or external geocoding are used. Previously
optional Neshan SDK/configuration is inactive and excluded from the Angular
assets. It must not be used without a separate approved provider decision.

OSM data is open; the community tile servers are capacity-limited, best-effort,
and not a guaranteed free production hosting service. Before high-volume or
commercial rollout, review the [OSMF Tile Usage Policy](https://operations.osmfoundation.org/policies/tiles/)
and choose a compliant hosted OSM-derived service or self-hosted tiles if needed.

### Central SSO presentation
The independent `feature/core-platform-sso` branch supports a local CorePlatform
portal → Imbria → PerTime sign-in walkthrough. See the [Persian runbook](docs/deployment/CORE_PLATFORM_SSO_FA.md).
