# PerTime Laravel/React implementation and parity

Approved branch: `feature/laravel-react-integration`. Reference: .NET/Angular
beta.29, commit `7134b98d3ba9ae5f2f39c81b71ca1e74306a990f`. This is a
real independently runnable product port, not a change to the original branch
or a production release.

| Area | Implemented in this variant | Verification / limits |
|---|---|---|
| Identity and ACL | Four-digit OTP, Iranian mobile validation, role-specific sessions and logout, admin password login, explicit registration, independent OTP/role throttles | PHP feature tests and browser login; HTTP fake VerifyLookup; live credentials / approved template still required |
| Business directory | Provider onboarding, own services, categories, local photos, member-first cursor explore, skeleton / infinite scroll | SQLite seeded data, browser directory and provider panel, tenant isolation tests |
| Consent and QR | Provider invitations and opt-in acceptance, rejection/revocation, one-use invitation / separate check-in, notification | PostgreSQL real concurrent HTTP checks; browser QR generation/redemption; physical camera remains untested |
| Scheduling | Weekly intervals, breaks, holidays, slot length/capacity, booking requests, decision/cancel/reschedule, vacancy watch | PostgreSQL capacity/overlap and SQLite tests; browser slot booking/approval |
| Visits and recurrence | Scoped visit history, custom-field snapshots, recurrence, preferred days, due overrides, internal reminders, SMS opt-in | SQLite tests and real concurrent PostgreSQL worker dedup; advanced feature-by-feature UI comparison remains required |
| Administration | Dark RTL dashboard, actual reporting, categories, fields, business creation/edit, records, reminder default | SQLite routes and real desktop browser. Some record views are read-only by design; complete operations and permissions review still required |
| Support | Central ticket, role/owner isolation, reply/status; no direct customer-business chat | PHP and PostgreSQL HTTP tests; real React views |
| Billing | Real DB plans/subscription/ledger, local simulated gateway success or failure, idempotent settlement, tariff | Four concurrent PostgreSQL payments give one credit; only test gateway available; live payment gateway has not been configured |
| SMS reminders | Durable one-shot claim, verified-only funding, immutable tariff, reservation, unknown hold, status reconciliation | SQLite fake-transport tests, PostgreSQL schema applied; no real delivery sent or enabled; real credentials, sender, production acceptance required |
| PWA and design | React Persian RTL, Vazirmatn, PDF-derived mobile shells, network-first cached public shell and static service worker, private API uncached | Browser 400px mobile and desktop admin; production offline public shell 200 via service worker; physical install, pixel-level parity and accessibility audit remain |
| Deployment | Branch-specific quality gates, separate migration schema and development setup | Local SQLite/PG real tests, no Production deployment; full deploy/monitor/restore drill and load tests remain |

## Evidence

- PHP feature suite: 20 passed, 397 assertions (local SQLite).
- PostgreSQL 17.12: 7 real concurrency / isolation scenarios passed. New
  schema migrated and re-applied, four concurrent payment settlement
  requests resulted in one wallet credit, four simultaneous reminder runs
  produced one dispatch and notification.
- React: 14 Vitest tests passed, TypeScript strict/Vite production build
  passed, Chromium against actual Laravel in a disposable SQLite database
  verified OTP, member-first explore, exact-slot booking and provider approval,
  QR invitation and redemption, sandbox failure, admin and independent logout, first-time guide, saved recurrence preferences/override and photo upload. Production PWA offline public shell test passed with no cached API.
- Composer and npm audits: no known vulnerability advisories at test time.
- Laravel Pint check passed. Fresh Composer setup/migrations and local seed succeeded; 14 businesses, 6 photo records/files and 6 category-specific fields. Repeated setup preserved the existing APP_KEY/configuration. Gitleaks detected no leaks.

## Next release gates

1. Close remaining advanced page-level parity and destructive/edge-case test
   coverage against the reference branch. The current API is independently
   typed; it is not guaranteed to be wire-compatible with every historical
   .NET DTO. Route inventory: [laravel-react-routes.json](../api/laravel-react-routes.json).
2. Conduct a full physical camera/PWA installation and visual acceptance
   against both original design PDFs at target widths.
3. For real deployments, dedicated PostgreSQL schema, TLS, secure secret
   injection, validated backup/restore, production CI/CD and monitoring,
   privacy/security review, and load tests. Importing existing .NET data is a
   separate authorized migration with reconciliation; no existing data is
   imported or deleted by this variant.
4. Production OTP and reminder SMS need owner-approved credentials/templates,
   sender, cutover, and explicit billed-service approval. Live payments need
   gateway credentials and server-side verification, reconciliation and a
   separate authorized transaction test. No live SMS or payments were made.

The original .NET/Angular reference remains available on its independent
branch and Git history. Do not mark the variant fully production-ready before
these gates are resolved.

## Stage 61-LR matrix against `be9cf56a1ce9fe823634dd9238a85861cb62f081`

This milestone is intentionally not an automatic claim of full application or
wire-contract parity. It preserves the approved Laravel/React architecture,
separate schema, original branch, payment sandbox and fixture-only local OTP.

| Requirement | Implementation / remaining limit |
|---|---|
| Local OTP and independent role access | Generated four-digit fixture prefill requires both authorized local access-mode and valid private response; real OTP stays manual, no external messages. Identity endpoint enforces panel header before challenge consumption. |
| Independent three panels | Dedicated React entrypoints, route allowlists, manifests, caches, separate host edge templates, same-origin API and independent HttpOnly sessions. Actual production IP/domain and container deployment require release setup. |
| Real-time booking | Durable account/role revision in same transaction as creation/status/reschedule; authenticated origin/role/session websocket gateway sends content-free invalidation; both participants re-fetch the protected API. |
| Customer home | Dedicated bounded Tehran seven-calendar-day query, customer-owned and currently granted businesses only; pagination. |
| Calendar and capacity | Future booking date/grid, occupied disabled, interval/holiday and customer-overlap validation; database transaction locks. Mixed service duration vs grid spacing supported. |
| Recurring visit | Hour/day/Persian month/year; new snapshots retain original recurrence amount/unit and precise UTC due time, dates for legacy visits. Historical visits preserved. |
| Appointment reminders | Preferred hours/days lead, in-app notice, shared durable SMS ledger with existing verified funding and tariff/hold/status reconciliation, account-owned encrypted device subscriptions and one-shot push dispatch. Real provider/SMS/push delivery remains disabled until configured and approved; physical mobile push not tested. |
| Business photo/location | Square profile action sheet with upload/replace/remove, private validated image pipeline, map-only coordinates, `provider/edit`. No paid map service. |
| Provider category and visual detail | Existing Laravel single-category semantics remain; changing categories with a previously defined service catalog is blocked to protect snapshots. The reference's multi-activity catalog and complete pixel/interaction acceptance of customer/provider and updated admin design require further work. Native select-based recurrence pickers are functional, not a claim of exact visual wheel parity. |
| Additional production gates | Actual Docker deployment, separate IP/TLS, data import, key rotation, payment provider, SMS/VAPID sender credentials, physical install/camera, load/security review remain pending. No production changes. |

New schema is additive with nullable legacy-compatible fields; appointment
reminder tables and shared ledger preserve existing SMS history. An explicitly
destructive rollback is blocked. No external provider sends occurred.

### Verified integrated milestone

- PHP 8.4.29: 32 tests, 620 assertions; full Laravel Pint passed.
- PostgreSQL 17.12: 7 real concurrent HTTP/migration scenarios passed after
  the transactional revision integration. Includes capacity, cross-business
  collision, QR consent/check-in, sandbox payment settlement, private
  support ticket and recurring reminder deduplication.
- React 21 tests in 6 files, strict TypeScript/Vite combined production build
  and all three separate panel builds passed; WebSocket gateway 2 tests passed.
- Actual Chromium against a fresh synthetic SQLite API: combined portal
  login, local prefill, guide, member-first explore, configured booking,
  provider approval, recurrence preference, invitation/check-in QR, admin
  catalog/dashboard and independent logout passed. Focused media browser
  passed square hidden chooser, replace/cancel/remove/reload, map-only
  save/clear, no onboarding redirect and 320/400px. Map tiles intercepted.
- Actual independent built portals: fixed role routes/manifest/API isolation;
  native WebSocket create/accept/cancel invalidation for customer and provider,
  outsider/role/Origin denial, idempotency, revocation and role-scoped logout.
- PWA compiled public root shell offline 200, static assets cached, no API
  caching. Physical device push delivery remains unverified.
- Composer and npm audits zero advisories. Frozen dependency changes include
  minishlink/web-push 11.0.1 and advisory fixes Carbon 3.17.0/CommonMark 2.12.0.
- In-browser synthetic OTP setup/HTTP acceptance, fake SMS verification and
  encrypted account/device ownership, push dispatch dedup and appointment SMS
  funding/unknown hold/exact acknowledgement verified with no real provider.
- Docker image/edge deployment and hosted workflow verification are not
  claimed locally; the branch-specific workflows exercise these separately.

## Stage 61-LR2 activity parity closed

The former single-category *restriction* (change blocked if any historic service
exists) is resolved. The original .NET behavior is one current activity plus
immutable per-service historical category; no simultaneous active-category
model. Provider, profile and administrator share the transition guard. Explicit
retirement preserves old visits, appointments and consent history, and allows
existing appointments to be handled without new offerings of retired services.
See [activity catalog](../api/laravel-activity-catalog.md) for precise API, migration
and actual old-database/real-browser/PG concurrency verification. Single-field
scrollable selection replaces the previous flat numeric controls for recurrence
and duration. Complete visual acceptance across all pages and production/physical
provider gates remain distinct.

## Stage 61-LR3 targeted visual alignment

Customer home, member-first directory, and administrator dashboard aligned to
reference PDF/Angular assets and approved dark admin direction. Actual responsive
browser and API state checks are in [visual mapping](../../design/figma-mapping/LARAVEL-REACT-DASHBOARD-DIRECTORY.md).
This closes those major screens, not pixel-perfect parity across every page.
Remaining visual states, grouped administration/navigation search, physical
PWA/camera/push, real sender/payment providers, release security/load and
actual production deployment remain separate gates.

### Integrated verification against current deployment hotfix parent

- PHP 33 tests / 712 assertions, full Pint; native PostgreSQL 17.12 eight
  real concurrency and migration scenarios; populated previous-version
  SQLite and PostgreSQL migration history preserved.
- React 26 tests / 8 files, strict TypeScript combined and independent
  customer/provider/admin Vite builds; WebSocket gateway 2 tests. Composer
  and npm audits zero advisories.
- Actual combined browser role authentication, customer/provider booking,
  OTP, QR/check-in, role-specific logout, administrator dashboard/catalog
  passed with integrated visual and activity code. Focused visual browser
  passed all 320/390/1280 width cases, populated recent booking, truthful
  chart values, bookmark/mute and member-first directory. Focused activity
  browser passed against upgraded legacy SQLite including 320/400 widths.
- Native realtime API create/accept/cancel, unauthorized/outside/revoked
  scope and idempotency passed; compiled PWA public shell offline 200, no
  private API cache. The existing pinned gateway HTTPS edge hotfix is
  preserved; deployment and hosted workflow results remain independently tracked.

## Stage 62-LR — Public profile and customer-initiated membership

The customer business card opens a public discovery profile and offers a
customer-initiated membership request. This is a separate consent direction
from the existing provider invitation/QR: the provider must approve an incoming
customer request, whereas a provider invitation requires customer approval.
Existing closed relations cannot be reopened by a new request. Safe public
metadata only; existing member-only endpoints remain independently guarded.
Real native database concurrency, populated legacy migrations, two-role browser
and actual WebSocket invalidation verified; see [detailed contract](../api/laravel-public-membership.md).
