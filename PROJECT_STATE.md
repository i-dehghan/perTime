# Project state

Phase 0 is in progress on `feature/phase-zero-integration`, based on
`741dae7230236ff8bd043fc26dda585c7c132281` on the same local branch.
The user confirmed the existing public `i-dehghan/perTime` repository as
`origin`. Fetch succeeded and no remote branches were present. The GitHub CLI
is unauthenticated.

- Backend: .NET SDK 10.0.115 restore from local cache and build succeeded with
  zero warnings and errors. The NuGet audit completed with the patched OpenAPI
  dependency and no warnings.
- Integration: the CI script starts a uniquely named PostgreSQL 17.12
  environment and binds both services to ephemeral loopback ports. Local
  execution passed all HTTP smoke assertions with PostgreSQL available and
  after stopping it. The temporary container, network and volume were removed.
- Web: Angular 21.2.26 production PWA build passed. The loopback preview served
  the page, manifest, icons and worker configuration with HTTP 200. The browser
  rendered the shell and requested the worker and prefetch assets. Offline
  reload and installation were not explicitly tested.
- Combined preview: Angular and the versioned status endpoint run from the
  API host at port 5080 with a temporary PostgreSQL database. The browser
  displayed readiness and completed a manual retry. API and Angular builds
  succeeded. Integration tests assert both readiness states and no-store.
- Mobile: native development and CI are paused at the user's direction.
  Angular PWA is the active client delivery path.
- Figma: read-only metadata verified for the style guide, UI, components and icons.
  The supplied initial page has no frames. Visual comparison is pending.
- CI: GitHub Actions definition is local and has not run.
- Database migrations: `InitialOtpChallenges` adds the identity challenge
  table. It was applied twice to an isolated integration database to verify
  that a second migration run is safe.
  The explicit preview command applied it to the dedicated browser-preview database.

- Identity MVP began with Iranian mobile syntax validation and canonicalization,
  a documented versioned endpoint and OTP domain rules. The owner approved the
  OTP and session policy recorded in ADR 0002.
  The full build, identity checks and PostgreSQL integration suite passed.

- Identity persistence: PostgreSQL enforces a single current challenge per
  destination digest, resend cooldown, expiry and transactional attempt or
  consumption updates. PostgreSQL concurrency and API smoke tests passed. The
  API host does not yet expose OTP issuance or login.

- OTP requests and verification are connected to the PostgreSQL store through
  the application service. The integration harness validated delivery with an
  in-memory adapter and verified against a second store instance.
- Browser preview: Angular and Swagger run on loopback port 5082 and Adminer
  on 5083. All surfaces returned HTTP 200 and rendered in separate Codex
  browser tabs. The native Chrome connection was unavailable. Adminer opened
  at its login screen. Database readiness and the OTP table were verified.

- Frontend-first delivery: six Angular preview routes cover splash, sign-in
  and four-digit verification for Customer and Provider. Fifty-seven additional
  full-height frames and separate overlays remain. The admin design and Dana
  font have not been identified in usable form. The previous OTP approval was
  withdrawn. The backend prototype is not connected to the preview forms.
  On loopback, both verification previews generate and fill a four-digit
  demo code in browser memory and compare it locally on submission. The Figma
  two-minute timer runs locally and unlocks demo code regeneration.
- Local demo credentials supplied by the owner are reserved for later local
  account provisioning. No credential values are stored in the repository.

Next: continue the customer and provider screens from their Figma nodes.
Backend service work follows the frontend. Renewing the Figma session and
reading design context failed because the connector returned Unknown tool.
Automatic approval review returned HTTP 404 when attempting to refresh Git.
The current frontend changes are local and uncommitted.

## Customer dashboard preview package

- Remote branch head verified through GitHub: `411e30aacc40dd42c87358f40d29e66dc46ef2a3`.
- Angular customer home route, sample appointment search and today filter prepared.
- Export `03.033-45.png` used as visual reference; exact Figma node mapping and Dana font remain pending.
- Preview data only; no authentication policy, backend or migration changes.
- Local Git checkout and Angular build were unavailable in the packaging environment.
- Next: verify on the owner checkout, then implement customer business navigation.


## Step 02 — Design preview expansion

- Remote HEAD checked via GitHub: `411e30aacc40dd42c87358f40d29e66dc46ef2a3`.
- Package requires step 01; local Git status and Angular build were unavailable to the packaging environment.
- Added 15 partial interactive RTL preview routes and a separate gallery of 63 original PNG exports and 12 SVG assets. These are not 63 implemented screens.
- Preview forms and chat are local only; remaining screens, visual fidelity, Dana font, tests and API integration are pending. No migrations or backend changes.


## Step 03 — RTL and preview expansion

- Remote HEAD verified via GitHub: `411e30aacc40dd42c87358f40d29e66dc46ef2a3`. Local Git and Angular build not verified.
- Replaced text chevrons with explicit SVG paths in shared preview; added 16 routes with local preview controls. Design fidelity and state variants remain pending. No API, authentication, payment or camera integration; no migrations.


## Step 04 — Customer detail states

- Remote base verified via GitHub: `402a925348168ebd487d3b8180207331c5c132ee`. Local checkout unavailable.
- Expanded customer business appointment and review tabs and request state filters using exports 49, 50 and 59 as reference. Data and controls are preview-only.
- No new routes, backend or migrations. Angular build and browser fidelity pending. Remaining: booking calendar, service history, other customer states, provider flows, visual review and admin design.


## Step 05 — Customer booking and service details

- Remote base 402a925; requires locally applied step 04.
- Added Persian calendar navigation, local time selection, service details and sample service history in existing routes. No real reservations or persistence.
- Visual reference exports 47–49; calendar is a PRD-based provisional layout. Angular build and visual verification pending. No backend or migration changes.


## Step 06 — Customer preview management

- GitHub last observed 402a925; owner reported later push, not independently visible. Requires exact step 05 file contents.
- In-memory booking list, edit/cancel confirmation, reminder settings and support ticket list/create/reply previews. PRD-based provisional layout; no verified frame mapping, backend, migration or real notifications. Angular build pending.
- Next: provider client registration and details.


## Step 07 — Provider client management preview

- Phase 0; remote head observed 402a925; package based on exact step 06 preview files, later pushes not independently verified.
- Added in-memory client list/add/confirmation preview, client details, visit create/edit/history, example mileage and optional next visit date. No real OTP or backend; native date controls display a Persian date summary. Frames 18–21 consulted; exact visual fidelity pending.
- Model validation and installer fixture checks passed; Angular build pending. No migrations. Next: provider appointments, wallet transactions and received reviews.


## Step 08 — Provider operations and Jalali dates

- Remote HEAD verified via GitHub: 72bf9f1507003a4f0fe8d57124737185ebe7a51a. Requires step 07 files. Local checkout and Angular build unavailable.
- Added local provider booking requests, wallet credit and transaction details, received review preview and two daily work intervals. Replaced native date controls in provider visit forms with shared Persian calendar. Date-only values remain ISO internally; display and picker use Persian calendar. All preview data is in memory; no payment, SMS or backend changes.
- Reference exports 17, 23, 24, 29, 31 consulted; exact design fidelity and full-project date audit pending.


## Step 09 — Provider UI refinement

- Remote HEAD observed 72bf9f1; requires exact step 08 preview files. Improved onboarding with cropped export illustrations (2–4), local setup validation and draft, category-dependent demo services, provider dashboard derived from local data, isolated chat threads and conditional sample mileage. Full dynamic field schema, visual fidelity, global Jalali audit and Angular build pending. No backend or migrations.


## Step 10 — Remaining UI preview expansion

- Remote HEAD observed 72bf9f1; requires step 09. Added provisional admin dashboard and nine local management previews, customer category artwork and shared avatar/RTL refinements. Admin designs are not present in the inspected export; no real permissions, API or persistent data. Full 63-frame comparison, Dana, dynamic provider fields, browser and Angular build checks remain pending. No migrations.


## Step 11 — Frontend stabilization (partial)

- Phase 0; remote HEAD verified via GitHub: `9d8a179fbcd87a8dc748acb485330a880b32eb7e`. Direct Git access unavailable (DNS); local checkout not verified. Modified-file baseline blobs were matched to the remote tree. Package is uncommitted.
- Shared Persian date picker for inline customer booking and provider visit forms, explicit Persian dashboard date, next-visit minimum date, shared SVG navigation and contextual back links; dashboard ring and avatar refinements based on export 45.
- Shared in-memory preview catalog: category hierarchy, category-scoped services and text/number/choice fields defined in admin, validation, and field snapshots in visit history. Existing example catalog is seeded; no production data, authorization or persistence. Editing a visit keeps its original service and field definitions. Numeric validation is generic; domain-specific constraints remain backend work.
- Lazy-cache category/onboarding artwork; reference gallery was already outside precache. First offline access to uncached artwork may not display it.
- Added `design/figma-mapping/STEP-11-AUDIT.md` (63 source exports, dimensions, provisional routes, all visual approval pending), and model checks (16/16 passed on Node 22.16, also with Asia/Tehran TZ; pure TypeScript strict check, syntax transpilation of changed TS files, installer idempotence and conflict rejection passed on a fixture). Full Angular build, template type checking, browser comparison, PWA install/offline tests, full feature decomposition, Dana and approved admin design remain pending. No new dependencies, backend changes or migrations.


## Step 12 — Frontend quality pass (partial)

- Base remote `b46e361140ba98269f4f58bef6d3b738e6b0a02e`; owner reported Angular build success and 16/16 tests for Step 11, remote commit confirmed. No local Git checkout; direct remote DNS unavailable.
- Corrected admin dashboard page type, extracted screen metadata and frame gallery, added native dialog/mobile bottom-sheet for admin forms and visit cancellation, narrow-screen and date-control safeguards. Gallery now links all 63 candidate routes to original reference images; source dimensions checked, visual approval not implied.
- Model tests and installer checks run in packaging fixture; Angular build, actual browser dialog/focus/RTL/responsive/PWA checks pending. Full feature decomposition, Dana font and approved admin design remain open. No dependencies, backend changes or migrations.


## Step 13 — Preview behavior and acceptance harness (partial)

- Base remote `9d3d68fbe5c67157ecc3f2b7f2cad7f60f7a7c1f`. Packaging from prior ZIP files with modified baseline blobs verified against remote. No local Git checkout; direct Git DNS unavailable.
- Extracted six standalone feature groups (provider operations, provider clients/visits, customer business/booking, setup, messaging, profile) behind the unchanged route shell, in-memory preview state and pure interactions; fixed customer profile draft, category-level demo bookmarks and review state across navigation, stable local IDs, stale booking edit guard, work-hour validation, disabled date navigation, dialog focus restoration and narrow admin controls. No production persistence or auth changes.
- Added a browser acceptance harness and documented manual design approval gates. Independent lazy chunks per feature remain optional; actual browser/PWA run against production build, visual approval of 63 frames, authorized Dana and approved admin design remain pending. No new application dependencies or migrations.
- Packaging verification: 22 model/source checks on Node 22.16 (also Asia/Tehran), TypeScript syntax transpilation, Python harness syntax and fixture installer checks. No full Angular build: npm registry DNS unavailable.

## Step 13 — Frontend browser acceptance

- Browser acceptance executed successfully on Linux with Google Chrome
  on 2026-12-15.
- All 154 browser checks passed, including 150 route/viewport checks,
  admin modal focus, cancellation sheet, Jalali booking selection
  and service-worker-controlled offline reload.
- Calendar audit now uses retrying Playwright assertions.
- API status returns 404 in the static frontend test environment.
- Frontend preview accepted for backend integration development.
- Exact Figma visual fidelity, licensed Dana font, approved admin
  design and full production integration remain pending.

## Step 14 — Customer directory and dashboard (preview)

- Base remote `e6b4bb85981288f6f822d16ba3f0ab0e2e31d74e` verified through GitHub. Previous 154/154 browser checks were owner-executed on Step 13. No local Git checkout; direct Git DNS unavailable. Existing modified baseline blobs matched the remote tree.
- New owner design exports `end user.svg` and `Provider.webp` supersede the old visual reference for future work. Step 14 covers customer directory and dashboard only. Added six synthetic businesses linked to the active catalog, per-business bookmarks, ratings, reviews, appointments, query-param navigation, Persian date/status filters, contextual dashboard actions, Tehran sample opening hours, extracted customer artwork and a labeled static map illustration. Removed legacy category bookmarks. Existing booking calendar retained; added prevention of duplicate local time slots for the same business. Minimal sample unread indicator clears on opening the conversation.
- All data remains session-local. No actual availability, real address, geolocation, external map, authentication policy, backend, dependencies or migrations. Automotive covers use neutral placeholders. Exact visual fidelity and approved font remain open.
- Verification: 30/30 model/source checks in Node 22.16 and with TZ=Asia/Tehran; strict pure model check, syntax transpilation of 12 modified/new TS sources, Python harness syntax and image checks passed. Angular build and 158 expected browser checks (four new scenarios) are pending owner execution. See `design/figma-mapping/STEP-14-BUSINESS-AUDIT.md`.
- Next: verify this package, then complete new-design booking/request variants, messaging, registration/profile, provider notifications/operations and final visual audit before Backend integration.

## Step 15 — Iran map and location picker (preview)

- Verified base remote `42af03b7fd4c6520b73e715112f8f9bcae2b8ae7` on `feature/phase-zero-integration`; Step 14 is committed on GitHub. No direct Git checkout in packaging environment (DNS unavailable); all nine modified source/test baseline blobs matched the remote. Owner's Step 14 browser results were not supplied in this chat.
- Replaced customer detail map illustration with shared RTL IranMap. Six explicit synthetic WGS84 sample markers; map activation is opt-in. The default preview uses visible online OpenStreetMap raster tiles, Persian controls and city presets, map attribution, pan/zoom and offline/error messages. Tile labels are local labels, not guaranteed entirely Persian. The old illustration remains an unreferenced historical asset; it is no longer shown in details.
- Added optional official Neshan MapLibre SDK 6.16.0 runtime adapter, pinned local vendor preparation and ignored public Web Map configuration; no SDK binaries or API keys supplied. Supports map selection, provider branding and fallback when initialization fails. Actual SDK installation, service access and Persian label rendering require an authorized domain-restricted Web Map key and owner-side verification. No geolocation request or reverse geocoding.
- Provider setup/edit share map picking and validated Persian/Arabic manual coordinate input. Save commits coordinates to session-memory business draft, not backend. Approximate regional extent is not an authoritative Iran boundary check. No real addresses, API integration, new Angular dependencies, Docker/Flutter changes or database migrations.
- Verification in source fixture: 38/38 model/source checks on Node 22.16 and with TZ=Asia/Tehran; strict pure map/business model and DOM adapter TypeScript checks, seven shipped TS source syntax checks, map controller strict logic check against a minimal Angular type stub, Python browser harness syntax and installer fixture checks. Angular build and browser run remain pending (no Angular dependencies, registry DNS unavailable). Four new browser scenarios use controlled map responses/mock SDK with real third-party traffic blocked; expected audit total 162. Live service rendering requires manual verification.
- Next: verify map package and choose/provision production map service; then complete Jalali wheel/quick-date and request flows, messaging, registration/profile, provider notifications/operations and final visual audit. Approved Dana binary, full Persian map labels, real installability and final design fidelity remain open before Backend integration.


## Step 17 — isolated SQLite demo (partial)

Development-only opt-in loopback host, cookie sessions for three synthetic roles, SQLite visit storage and base due-date calculation. No SMS, production auth changes or PostgreSQL removal. Single synthetic customer/provider pair only. EnsureCreated is temporary; migrations, preferences, reminders, Angular integration and runtime tests pending. Base 0b3152e; .NET unavailable in packaging environment.


## Step 18 — Local connected demo
Added a separate Angular live route, persistent weekday preference and suggested due dates. Single synthetic relation only. Build and HTTP tests pending owner execution; SQLite advisory unresolved. Remote base 0b3152e plus local step 17.


## Step 19 — Demo catalog API
Additive SQLite tables and role-scoped catalog/business/client/service endpoints. Existing visits unchanged. No Angular integration, real customer identity, EF migrations or runtime verification yet. Base e220c16.


## Step 20A — Connected catalog UI
Base e8013ed. Existing live demo now supports persistent categories, businesses, clients and services via a shared catalog API client. Main design preview forms, identity linkage, dynamic fields and Angular build/browser verification pending. No backend or dependency changes.


## Step 20B — Admin category integration
Base e8013ed plus local 20A (owner Angular build passed). Existing admin category route connects to demo API, with explicit flat category creation and refresh. Provider main forms, browser verification and SQLite advisory pending. No backend changes.

## Step 21 — Existing login integration (partial)
Base e7cd255. Existing login forms use the demo session endpoint only when status advertises demo mode, verify role via /me and navigate to the existing home route. Local B Yekan preference only; no font binary redistribution. Angular build/browser verification and provider forms remain pending. No backend changes.

## Step 22 — Provider setup integration (uncommitted patch)
Base archive f0b6852; remote DNS unavailable. Existing provider setup/edit, category and service routes now use development demo API. Additive profile table stores identity draft, address, coordinates and category; ownership enforced. Existing business selection is explicit when multiple exist. Schedule, customer identity, dashboard and visits remain preview-only. No production auth changes or EF migration. Angular and .NET runtime checks pending.

## Step 23 — Persistent demo customer records and visits
Archive-based patch. Existing provider screens use business-scoped customer and visit endpoints; server computes baseline due and accepts optional override. Dynamic field persistence, dashboard integration and runtime verification remain pending. No production authentication changes or EF migrations.

## Step 24 — Connected provider dashboard and visit fields (uncommitted patch)

- Verified remote branch HEAD through GitHub: `7440c2899784ae4d63d49ee9ed980abeb9184e00`; owner archive has the identical Git archive comment. Direct Git fetch failed DNS; local fixture is an archive reconstruction, not the owner checkout.
- Provider dashboard now reads business-scoped customer records and visits, shows total customers/visits, upcoming visit due dates and five recent visits, supports search and explicit business selection, reloads on navigation or refresh. The selected business is retained in browser memory. Wallet and booking counts remain labeled demo data. Upcoming count is visit records with next date on or after today, not unique recurrence obligations; the recurrence engine is deferred.
- Admin can create persistent category-scoped text/number/choice field definitions in demo mode. Provider visit forms load these definitions, validate inputs, and store server-defined snapshots in the same transaction as the visit. Existing visit edits retain their original definitions; legacy visits have empty snapshots. Definition editing/deactivation is deferred. Two additive SQLite tables are initialized idempotently; no EF migration or PostgreSQL/auth changes. Demo only; synthetic data only.
- Original export frame 18 inspected; existing dashboard layout retained with additional data states and sections. Exact visual fidelity and approved admin design remain pending.
- Checks: existing 38/38 model/source tests passed in default and Asia/Tehran time zones; four changed TypeScript sources syntax-transpiled; SQLite schema initialization twice and legacy-row fallback passed in a Python SQLite fixture. Python demo API regression script syntax checked but not run against live .NET. Full Angular build, strict template checks, browser and .NET runtime tests pending owner execution (dependencies/SDK absent). No commit or push.
- Next: owner applies and verifies Step 24; Step 25 connects customer dashboard and service history.

## Step 25 — Connected customer panel (uncommitted patch)

- Base archive and GitHub remote HEAD match `1a541b87db7fbd8485becdb88ee05cf0da634227` on `feature/phase-zero-integration`. Direct Git remote access failed DNS; work is on a clean reconstructed archive, not the owner's working tree.
- Development-only customer account `customer-demo` maps server-side to the synthetic mobile `09120000000`. Customer-role endpoints return only businesses linked by that mobile and the corresponding visit snapshots, not provider notes or client IDs. No caller-supplied identity. Per-business enabled setting persists in one additive SQLite table and affects displayed upcoming due dates; disabling preserves history. This is not real identity, consent, or a reminder delivery engine.
- Existing customer home, business directory and details routes select a connected component when the status endpoint advertises demo mode. Static preview remains for non-demo status or HTTP 404; connection failures show retry. Connected home uses the existing ring geometry, search/today filter and live counts; directory has search/category filters; details display history and fields. Due counts are per visit record, not deduplicated recurrence obligations. Booking, reviews and saved-business screens explicitly report not connected in demo mode; no fake data is presented in these connected surfaces. Other preview areas remain unchanged. Exact visual fidelity pending; export 45 inspected.
- Verification: 38/38 existing Node model/source tests passed in default and Asia/Tehran time zones; four changed TS files syntax-transpiled; extracted SQL executed in Python SQLite with idempotent schema creation, cross-customer exclusion, default/disabled settings and legacy snapshot fallback. Added `apps/backend/tests/demo-step25.py` (syntax checked, not run against live .NET). Angular build/template checks, actual API and browser tests remain pending; SDK and installed Angular dependencies absent. No production auth, PostgreSQL, Flutter, Docker, dependency or EF migration changes. No commit/push.
- Next: owner verifies Step 25, then Step 26 connects due-date preferences and overrides.

## Step 26 — Customer preferred days and due-date overrides

- Verified clean remote base c0ea2df067f2c3e6661668121327195c5db0bfa8 on feature/phase-zero-integration (Step 25 already pushed). Reviewed AGENTS, product requirements, roadmap, Figma UI metadata and existing customer screens.
- Customer demo now persists preferred weekdays per linked business and an optional date override per owned visit. Server preserves the provider baseline and next date; selects the first preferred weekday on/after provider date (zero mask means unchanged); explicit customer override takes precedence. Reset returns to the suggested date without deleting the visit. Customer dashboard and history show effective due dates, with the existing Persian Jalali picker.
- Added two idempotent additive SQLite tables; no production migration, authentication policy changes, deletion, Docker or Flutter work. Synthetic demo identity only. Booking and recurrence deduplication are later stages.
- Verified .NET 10.0.100 restore/build (0 errors, existing NU1903 SQLitePCLRaw advisory), identity checks, Angular production build, 38/38 model/source checks in default and Asia/Tehran zones and live Step 24, 25 and 26 demo API assertions. Browser-level E2E not run (Chromium runtime unavailable). Existing Gitleaks history detections are Figma identifiers and synthetic fixture strings; no security policy changes.
- Next: Step 27 persist weekly work intervals, rest and holidays. No production or real SMS.

## Step 27 — Connected provider work schedule

- Clean remote base 1ecda9f6574c03dbafb07c789fedf794f3734746 verified; reviewed provider schedule UI and Figma working-hours metadata.
- Persist seven Persian-week-ordered days, one or two nonoverlapping same-day work intervals, rest between intervals and explicit Jalali holiday exceptions. At least one day active; holidays validated, deduplicated and sorted server-side. Scope is selected owned business only; empty unconfigured schedules block availability. Existing preview still works when demo is unavailable.
- One additive SQLite table (JSON configuration); reusable server availability function for Step 28; no existing data deletion, production migrations, auth, Docker or Flutter changes.
- Angular production and .NET builds succeeded; Identity, 38/38 model/source checks (default and Tehran), Step 24–27 live demo API assertions passed. Existing SQLite advisory remains; browser E2E not performed.
- Next: Step 28 booking workflows using schedule, rest and holiday validation.

## Step 28 — Demo booking lifecycle

- Clean remote base f9f3da8405fdf9ce8381e0195473f30a3c17d790 verified. Existing customer booking/history and provider request routes now show real demo bookings instead of sample records when demo mode is detected.
- Customer requests an explicit service, Jalali date and start/end within persistent hours; provider accepts/rejects/cancels, customer cancels or changes and returns to pending. One demo capacity per business and synthetic customer; pending and accepted block overlaps. Transactional check/write, same-day rest/holiday/past-time checks and status transition guards. Status events retained; no real messages, payment, public appointment or production capacity engine.
- Two additive SQLite tables and one index; existing records retained. Server role/ownership checks and no provider notes/mobile exposed to customer. Existing static design preview retained.
- Angular production and .NET build (0 compile errors, prior SQLite advisory), Identity, 38/38 model/source checks in default and Tehran, live Step 24–28 API tests including simultaneous competing requests (one success, one conflict) passed. Browser E2E not run.
- Next: Step 29 internal notifications, simulated reminders and durable deduplication.

## Step 29 — Internal notifications and recurring visit reminders

- Clean remote base 8d7fe09b29627cd1ca8831ae530095477033e4c3 verified. Internal notification screens for customer and provider; derive booking-event notifications and upcoming effective due-date reminders, persist read status and user lead-time/enable settings; explicit refresh generates idempotently. No external SMS, delivery worker or payment.
- Two additive SQLite tables; unique recipient/source keys prevent duplicate notifications. Permission and per-business reminder enable checks preserved. Existing historical notices retained even when preferences change. The user clarified the finished product must have three branded panels with no visible demo names/routes; Stage 30 uses supplied dark Figma admin design and Stage 31 cleans product routes/labels. This stage still runs strictly in Development; it does not claim production-ready identity or PostgreSQL.
- Angular production and .NET build (existing NU1903 advisory), Identity, 38/38 model/source checks in default and Tehran, live Step 24–29 API tests passed (Step 29 fixture fixed and rerun); no browser E2E. No Docker or Flutter.
- Next: Stage 30 connected admin dashboard and management screens, based on the new approved Figma design.

## Step 30 — Connected PerTime management panel

- Verified clean remote base 42163f19352dccb9d310f815d685a04d48bfe699. Admin route /admin and nine management sections, dark responsive RTL design adapted from user-approved Figma dashboard frame 54:3148 (sidebar 54:3149 and dashboard 54:3150). Figma icon assets stored locally; PerTime branding, live charts, city counts and recent booking data replace template demo statistics and imagery. Inspected actual desktop and mobile renders and fixed mobile overflow.
- Admin-only database summary, customer records, businesses, services, visits, bookings and notification listing; category/field/service edits, existing snapshot preservation, default reminder lead time and CSV exports. Explicit local admin session entry replaces automatic role switching on these new screens. Real account provisioning/authorization and paid service controls remain gated to their approved stages; no fake financial/user metrics.
- One additive SQLite configuration table; no existing data deletion or production migration. Existing development-only host remains isolated; stage 31 will remove preview/demo routes and messaging from the product.
- Angular production and .NET builds (existing NU1903 advisory only), Identity, 38/38 model/source checks in default and Tehran, Step 24–29 live API regressions and Step 30 fresh isolated API checks passed. Connected Chromium admin browser checks passed on desktop and mobile, including all nine routes, local assets, category persistence after reload and overflow. No Docker or Flutter.
- Next: Stage 31 unify branded portal routes and remove preview labels, run full connected user journeys, then real PostgreSQL and identity phases.

## Step 31 — Unified PerTime product routes and connected acceptance

- Clean remote base 88868a5e896147a393fdca1897bbd84481eb9375 verified. Root portal now offers Persian customer, business and management panels with PerTime branding. Active frontend routes no longer include live-demo, admin-preview, Figma reference, direct chat or fake wallet/review/scanner paths. Notifications replace chat navigation. Account profile uses server role/session with logout. Removed browser-only OTP generation and false success; local sign-in is explicitly local Development only. Customer and provider panels no longer fall back to fabricated records on connection failure.
- Stable connected application namespace /api/v1/workspace, matching header and status contract. Active local host/module/client/test names updated, old API route returns 404. Preserved Development + loopback guard and request header validation. Existing SQLite file/table/identity values retained for compatibility; fresh workspace uses pertime.db. Verified an existing Stage 30 SQLite database retained two businesses/three visits and was read successfully after upgrade. No database deletion or destructive migration.
- Real production identity, OTP delivery, consent, tenancy, PostgreSQL and external integrations remain pending; do not expose the local workspace in production. The user explicitly requested product rather than demo UI. Updated README and ROADMAP to approved plan. Direct chat/Flutter and Docker work remain excluded until approved stages.
- .NET build (0 compile errors, existing NU1903 SQLite advisory only), Identity, Angular production build and 38/38 model/source checks in default and Tehran passed. Live Step 24–30 API regressions passed in appropriate isolated databases. Browser admin desktop/mobile suite and fresh mobile customer/provider portal, schedule, booking, approval, notifications and logout journey passed with Chromium. Old routes redirect to the product portal; old API is 404 and missing write-header is rejected. Historical static design audit superseded by connected admin and portal acceptance.
- Next: Step 32 model production PostgreSQL persistence and additive migrations without Docker, deployment or destructive changes.

## Step 32 — Production PostgreSQL model and additive migration

- Verified clean remote base 4cd68e96e3c171bc0de458d695f8896a88893f4a. New dependency-free Operations domain and PostgreSQL mapping module, distinct schema and migration history. Initial migration adds 16 tables for accounts/roles, business and relationships, catalog, fields/snapshots, visits, preferences/overrides, schedules/holidays, bookings/events and notifications. Composite foreign keys, uniqueness, date/status checks, restrictive deletions and indexes. Tenant policies, real OTP, consent, recurrence, capacity and delivery engines remain later steps.
- Added explicit Development-only migration command, normal host persistence registration when connection supplied and independent synthetic PostgreSQL verification project. No production settings, data, real auth or Docker touched. Existing SQLite and identity migrations preserved. EF design transitive cryptography package references patched to 9.0.21 (Microsoft advisories GHSA-7hqp-7c5m-4vq6 and GHSA-846f-f764-76mx); the previous SQLitePCLRaw advisory remains confined to local workspace.
- Actual PostgreSQL 17.12 server unpacked and started locally without privileged install or Docker, loopback and SCRAM, isolated database. Applied existing identity and Operations migrations; repeated Operations migration twice, no pending migration, all 16 tables present. Rejected duplicate mobile/unsupported role, invalid consent and interval, cross-business visit/booking and duplicate notification source; valid synthetic records retained. .NET restore/build and identity checks, locked restore, idempotent SQL script without destructive Up statements, Angular production build and 38/38 model/source tests passed. No production migration or release.
- Next: Stage 33 use existing approved OTP policies, implement real server authentication/session endpoints; do not activate real SMS, change security policy, provision an actual admin or send external messages without separate approval.

## Step 33A — Session persistence and canonical account mobile (partial)

- Clean remote base d949fe5c186cde147349cc49d7f81453ac635c6c verified. Implemented the independent session persistence foundation: opaque random 256-bit tokens, only SHA-256 token digests persisted, explicit role membership, caller-supplied absolute expiration, validation, and idempotent revocation. No actual user provisioned, no session cookies/HTTP OTP endpoints activated.
- Additive account_sessions table, account-role composite FK and unique token digest. Expanded mobile storage to E.164 matching existing Identity ADR: convert already-valid Stage 32 national values losslessly after widening columns, before new format constraints. No record deleted. Automatic destructive Down is blocked. Tested actual migration on existing synthetic PostgreSQL data: all two account and one relationship records preserved and canonicalized. Fresh isolated PostgreSQL migrations applied twice; constraints, unassigned-role rejection, digest-only storage, invalid/expired/revoked-session rejection passed. Locked restore, .NET build (previous SQLite advisory only), identity checks, Angular production build and 38/38 model/source tests passed. No pending model changes; no production migration.
- Blocker: ADR 0002 expressly withdrew the previous OTP approval; Figma shows four digits while prototype uses six. In accordance with the owner's explicit security-policy approval gate, ask for a confirmed OTP/session policy before connecting HTTP login to the prototype. Never activate real SMS or configure external provider without separate approval. This is a partial, tested foundation commit, not completed Stage 33. Continue from approved policy and delivery configuration; Stage 34 consent workflow also follows the approved requirements.

## Step 33B — Approved OTP and HTTPS account authentication

- Verified clean remote base 5632dce2fb1acca04d73e3b8aead4f9cd9cb927e. Product owner selected the six-digit security option on 2026-12-21. Updated ADR 0002 and existing Figma-based access inputs to six digits, five-minute validity, five failed attempts, 60-second resend, absolute 24-hour server-side session.
- Added real Identity request/verify/me/logout handlers, PostgreSQL challenge and session integration, claims-based authentication and role validation (no automatic account provisioning or privilege granting), same-origin write header and Secure/HttpOnly/SameSite=Strict host-only cookie. OTP and session secrets never returned as JSON or stored by browser JavaScript. Source IP rate limiting is per instance; destination cooldown/attempts are atomic PostgreSQL operations. Resend preserves failed attempts during the active window and locks until expiry after five failures. Portal customer/provider/admin access forms connect to the real identity API; local workspace remains isolated. Profile/logout handles actual session; management data remains explicitly unavailable until production operations API integration.
- No new migration or existing data deletion in this step. Production SMS delivery is deliberately not registered: requests fail closed with 503 on HTTPS until an approved provider is connected at stage 42. Secret key is configuration-only. No real messages, actual admin provisioning, production deployment, Flutter or Docker work. Shared source rate limits/trusted ingress and retention remain release prerequisites; production business endpoints follow later stages.
- .NET locked restore/build (zero errors, existing SQLite advisory only), Angular production build, 39/39 model/source tests in default and Tehran, actual PostgreSQL 17.12 Identity and Operations checks, separate HTTPS Kestrel integration with test-only in-memory delivery passed (secure cookie, anonymous access rejection, required write header, invalid/replayed code, cooldown, denied unknown/unauthorized role, revoked cookie replay). Tested concurrent challenge verify and failures across resend. Actual production-shaped host without a delivery adapter returned HTTP 503; anonymous profile returned 401. Live isolated SQLite workspace Step 25/28/29 regressed successfully. No real SMS or browser-level production OTP test.
- Next: Stage 34 unique customer accounts and consent/relationship workflow. Confirm consent flow as required by PRD; continue independent scoped implementation without production data or externally delivered messages.

## Step 34A — Unique verified customer registration (partial)

- Clean remote base 61bf561992fff762fe2e10b1db0e7cd7654bad9a verified. Explicit customer self-registration uses the same server-side OTP proof, an entered display name, and a transactional PostgreSQL unique-mobile upsert. Concurrent registrations produce one account, preserve existing names/IDs and grant only the customer role, never provider/admin. Existing role-specific login remains unchanged. Customer login UI offers an explicit account creation choice and verifies the actual session. Challenge state stays in memory; no business relationship is automatically consented to.
- No new tables/migrations; existing canonical account and role constraints enforce uniqueness. Actual PostgreSQL 17.12 concurrent ten-registration test, profile preservation and existing account reuse passed; HTTPS registration rejects invalid/replayed OTP and refuses privileged role injection. Identity checks, locked restore, .NET build (existing local SQLite advisory), Angular production build and 39/39 model/source tests in default and Tehran passed. No real SMS or external communication.
- Remaining Stage 34: PRD requires confirmation of consent workflow. Requested owner choice: provider proposes a relationship that remains pending until customer explicitly accepts/rejects/revokes, or customer-only initiation. Until approved do not activate relationship writes. Independent tenant-scoped read authorization can proceed against pre-existing granted relationships.

## Step 35A — Tenant-scoped production reads (partial pending relationship writes)

- Verified clean remote base c315f9170348133b2a9caac87c933e8cac7e3929. Added reusable server-side TenantScope query predicates: provider role + owned business, customer role + matching canonical account + active granted consent. All private customer/visit/booking rows are filtered at the database query, not after loading. Customer read DTOs omit private provider notes and relationship identifiers; wrong business returns 404, wrong role 403. Added bounded pagination, no-store responses and real authenticated HTTPS /api/v1/operations/{provider,customer} business/visit/booking/customer reads.
- No migration, deletion, real SMS or production deployment. Existing composite foreign keys remain enforced. Pending/revoked/mismatched relationships never expose private rows; revocation hides data without deleting history. Relationship creation/consent transitions await Stage 34 decision; later writes must use the same validated scopes with transaction/concurrency checks. Angular still uses its existing local workspace for connected operations; production dashboard/read UI integration follows subsequent phases, not claimed complete.
- Locked restore and .NET build (zero errors, existing SQLite advisory), Angular production build, 39/39 model/source tests default and Tehran, actual PostgreSQL 17.12 integration and HTTPS tests passed: customer cannot use provider endpoints, provider cannot use customer endpoints, provider cannot access other owner's records, pending/revoked and mismatched account relations filtered, private provider notes excluded from customer DTO, pagination bounded, revocation preserves history. Registration/session regressions still pass.
- Next: Stage 34B once consent is confirmed, otherwise independent recurring-service calculations (Stage 36), with server-side consent scope and no external delivery.

## Step 36A — Recurring service calculation and production dashboard reads

- Verified clean remote base 366e2fe1c4fb5db9c1bea99e77e4142869c6af2b. Added calendar-day domain recurrence and PostgreSQL query selecting the latest visit per granted customer relationship and active business service, deterministically ordered by visit date, creation and ID. Historic records remain; no duplicate active obligation from older visits. Original base and provider due dates retained; preferred weekdays move forward within seven days, valid customer-owned override wins. Disabled reminders remain identifiable and lead time is read from existing preference (not invented).
- Added bounded provider/customer recurring read endpoints and aggregate customer recurrence endpoint. Connected existing Figma-based Angular customer home/business directory/details/history, appointment list and provider dashboard to authenticated PostgreSQL reads (while preserving isolated workspace behavior). Production read views do not offer unsupported writes; customer preference/override mutations, provider operations forms, booking changes and notifications remain subsequent production workflows. No new routes named demo, no migration, no actual delivery or production deployment.
- Locked restore and .NET build (zero errors, existing SQLite advisory), Angular production build and 39/39 model/source tests default and Tehran. Actual PostgreSQL 17.12 integration checks passed for deterministic latest visit, leap-month preferred weekday, valid and unrelated override, disabled reminder, cross-business and revoked consent; HTTPS aggregate/customer recurring access and private identifier exclusion validated. Prior identity/registration/tenant regressions passed. Browser-level E2E of production read panels not yet run.
- Next: Stage 34B still waits for confirmed consent policy; implement authorized customer preference and override writes where possible, then Stage 37 durable internal reminders and deduplication (no external SMS until approved).

## Step 36B — Production customer preferences and due-date writes

- Verified clean remote base 3f3139f76b4940743bd1551b2d53d10c10515600. Added persistent PostgreSQL read/write for granted customer business preferences (weekday mask, enable flag, explicitly chosen lead days) and authorized visit override/reset. The actual write transaction locks the granted relationship and revalidates canonical account and role. Same-origin HTTPS write header, strict input/date checks and bounded lead days; date calculations use Tehran calendar days. Null reset preserves the visit and preference history. No new migration.
- Connected existing customer business detail screen to preference and active due-date editor; provider and customer dashboards use effective dates. Existing isolated SQLite behavior retained. Booking/visit/business management production write flows and background reminders remain pending. No SMS or production deployment.
- Locked restore and .NET build (zero errors, existing SQLite advisory), Angular production build and 39/39 model/source tests default and Tehran. Actual PostgreSQL/HTTPS checks saved and reloaded preferences, changed/restored effective due, rejected invalid weekday mask and missing write header, rejected pending/revoked relationship writes, preserved previous history and passed identity/tenant/recurrence/registration checks. No browser-level E2E of production writes.
- Next: Stage 37 internal reminder generation and durable deduplication. Stage 34B still waits for confirmed consent policy.

## Step 37A — Durable in-app recurring reminders and background processing

- Verified clean remote base 71656e01d50a23eb8e8858407635eea2eb5f7e2b. Added PostgreSQL internal reminder generator using the latest active recurring obligation, explicit enabled preference and configured lead days. Tehran calendar date, granted canonical account/consent, and relationship locks with fresh recurrence recheck before insert. Notification source key contains visit + effective due date; existing unique recipient/source constraint and ON CONFLICT prevent duplicate writes across retries/instances. Historical notifications remain. No external delivery.
- Added opt-in hosted periodic worker (explicit Operations:InternalReminderWorkerEnabled and Operations:InternalReminderIntervalSeconds, no production activation). Logs aggregate count/type not personal content. Added customer-only recipient-scoped notification list and idempotent mark-read authenticated endpoints and connected existing Persian notification UI. Provider booking notifications follow Stage 38; no fabricated data.
- No migration, deletion, payment, SMS, Flutter, Docker or production deployment. Locked restore/.NET build (zero errors, existing SQLite advisory), Angular production build and 39/39 model/source tests default and Tehran. Actual PostgreSQL 17.12 integration: six concurrent generators created exactly one notification, repeat generated zero, revoked did not generate; HTTPS recipient isolation and mark-read persistence passed. Ran actual hosted worker on isolated synthetic PostgreSQL, first fixture override was invalid (same day as visit); corrected synthetic date and verified exactly one persisted reminder from automatic startup pass. No production/browser E2E; external delivery and release monitoring remain pending.
- Next: Stage 38 booking capacity/conflict engine, or the pending Stage 34B consent flow if the owner responds.

## Step 38A — Production booking engine, capacity and conflict prevention

- Verified clean remote base 59f488c67fd36a1d76ecf3cfe53080903c9bb421. Added PostgreSQL booking lifecycle: customer request, reschedule/cancel, provider approve/reject/cancel; active pending and accepted bookings reserve capacity. Server requires role, business ownership or matching granted canonical customer relationship, valid active service, future Tehran calendar/time, configured working interval (Saturday=0) and non-holiday date. Row locks in fixed account-then-business order serialize both capacity and global customer time conflicts, across API instances. Half-open sweep algorithm counts peak simultaneous reservations rather than incorrectly summing all intersecting intervals; adjacent appointments allowed. Status transition/event history atomic; every accepted mutation audited.
- Additive EF migration BusinessBookingCapacity adds positive capacity 1–100 with default 1 matching prior single-slot behavior; configurable by business owner, rejects reducing below active demand. No old rows deleted; destructive Down blocked. Actual prior synthetic Stage 37 database upgraded and business rows retained. No production migration. Production booking options and mutation APIs exposed; UI booking form and production schedule configuration remain explicitly pending Stage 38B.
- Locked restore/.NET build (zero errors, existing SQLite advisory), EF has-pending-model-changes clean, Angular production build and 39/39 model/source tests default and Tehran. Actual PostgreSQL 17.12 integration passed simultaneous capacity-one requests (one success/one conflict), capacity-two acceptance then rejection, cross-business customer overlap, adjacent slot, out-of-hours, capacity reduction protection, owner approval, reschedule, cancel and event history checks. Actual HTTPS production-shaped harness tested booking options/create, duplicate 409, pending consent denial, provider capacity/approval and cross-tenant access. Previous identity, registration, recurrence, reminder and scope tests pass.
- Next: Stage 38B connect existing booking screens and production schedule configuration. Stage 34B remains pending required consent decision; actual SMS/payments and production release not authorized.

## Step 38B — Production booking forms

- Verified clean remote base a1b86da8a361eeb033bd5df32f4e6d8a7e6826d4. Existing Figma-based Persian booking panel now selects the isolated workspace or authenticated production Operations API according to host status. Both customer and provider panels use actual UUID businesses/services/appointments and server working intervals, Jalali date picker, request/reschedule/cancel and provider approval/rejection/cancellation; provider capacity editor is connected. Customer business details expose actual booking route, no new sample route. Provider/customer booking reads supply scoped service names (provider-only customer label) and status; private customer labels excluded from customer reads.
- No migration, deletion, external messages or production activation. Real schedule configuration remains pending Stage 38C; existing production booking engine uses persisted schedules and rejects unconfigured hours. Service catalog/business setup and customer consent follow remaining approved work. No claim of production release.
- Locked restore/.NET build zero errors (existing local-only SQLite advisory), Angular production build and 39/39 model/source tests default and Tehran. Actual HTTPS/PostgreSQL authentication, booking lifecycle, provider capacity and readable service/customer label assertions passed; browser-level production booking flow not yet run.
- Next: Stage 38C production work schedule/holidays and capacity controls complete, then secure QR stage 39. Stage 34B still waits for confirmed consent policy.

## Step 38C — Production working hours, rest and holiday configuration

- Verified clean remote base 21764b2a7c387bef25f960c9745be50bbf2255fd. Added provider-owned work schedule read/write, seven Persian-week days (Saturday=0), one or two separated time periods, holiday dates and server-side validation. Schedule transaction acquires the same business lock as booking and capacity updates; changes that would invalidate existing future pending/accepted reservations are refused. Existing provider Figma-based working-hours/holiday form connected to production API; local workspace remains unchanged.
- Additive ActiveScheduleEntries migration adds IsActive to work intervals and holidays with default true. Disabled intervals and removed holidays remain in database as inactive rows; no destructive migration or data deletion. Booking availability and options exclude inactive rows. Actual previous synthetic database upgrade preserved existing work intervals. Destructive Down blocked; no production migration.
- Locked restore/.NET build zero errors (existing local-only SQLite advisory), EF model and snapshot consistent, Angular production build and 39/39 model/source tests default and Tehran. Actual PostgreSQL/HTTPS booking/schedule tests passed owner/cross-tenant isolation, conflicting holiday refusal preserving active bookings, added holiday blocking new bookings, removal without deletion and successful subsequent booking. Identity/registration/tenant/recurrence/notification tests pass. No production/browser E2E or external SMS.
- Next: Stage 39 secure QR identification and check-in; Stage 34B still waits for required confirmation of consent workflow. Remaining production business setup/catalog/admin functions follow approved roadmap.

## Step 39 — Secure customer QR check-in

- Verified clean remote base 36e9ffa0a03d746faa762855e7184ec8c25debe0. Customer generates a business-bound two-minute, opaque 256-bit one-time QR only with active granted, canonical account relationship. Renewal revokes previous unredeemed grants. Provider redemption requires authenticated owner of the exact selected business, revalidates consent under relationship lock and consumes atomically. No mobile/account data in QR payload and only SHA-256 digest persisted. Receipt records actor/timestamps/relationship; it identifies and admits the customer, not an automatic service visit. Source-IP throttling and same-origin HTTPS write header; no external QR service.
- Added additive CustomerCheckInTokens migration (one audit table, composite relationship FK, restrictive account FKs, expiry/revocation/redeemed integrity and unique digest). Existing synthetic relationships preserved, destructive Down blocked. Actual customer/provider profile links and Persian check-in screen with local QR generation and camera scan/manual entry. Pinned qrcode 1.5.4, @zxing/browser 0.2.1 and @types/qrcode 1.5.6; npm locked install verified; npm production audit reported zero advisories. Angular warns qrcode/dijkstrajs CommonJS optimization only. No production migration, camera use in actual customer data or deployment.
- Locked restore/.NET build zero errors (existing local-only SQLite advisory), EF migration/snapshot consistent, Angular production build and 40/40 model/source/QR-encoding tests default and Tehran. Actual PostgreSQL 17.12 integration verified rotation, digest-only storage, wrong business and role rejection, exactly one concurrent redemption among eight, expiry and revoked consent rejection. HTTPS customer issue/provider redemption/replay and pending consent tests passed. Existing booking, schedule, reminder, identity, registration and scope regressions passed. Local generated QR PNG was decoded back to exact synthetic payload via ZXing. Physical device camera scanning/browser E2E remains unverified.
- Next: Stage 40 subscription plans and time-based entitlement; no real payment. Stage 34B remains pending required consent workflow selection.

## Step 40 — Configurable subscription plans and time-based entitlements

- Verified clean remote base 03adb9d780e067034b8bbb7775a0c3ff01b47e4b. Added persisted admin-managed plans (name, configurable day duration, price in explicit IRR, enablement) without seeded arbitrary prices. Admin-only manual entitlement recording (no financial charge and no payment settlement), unique request ID per business with transactional business lock and preserved plan/name/duration/price snapshot. Renewals queue after current entitlement; state derived from UTC start/end exclusive boundary. Provider sees active catalog and history of owned business only. No enforcement that would disable existing business functionality before commercial rules and payment approvals.
- Added additive BusinessSubscriptions migration for plans and subscription history, indexes and restrictive FKs; no destructive Down. Previous synthetic business data preserved; no production migration. Added plan/subscription management page to dark administration panel and provider subscription page, with clear manual/no-real-payment messaging. Existing production admin operational dashboard/catalog remain separate Stage 46 work.
- Locked restore/.NET build zero errors (existing local-only SQLite advisory), EF model snapshot consistent, Angular production build (existing QR CommonJS warnings) and 40/40 model/source tests default and Tehran. Actual PostgreSQL 17.12 integration checks verified six concurrent identical grant requests created one entitlement, owner isolation, admin-only plan edits, plan snapshots, nonoverlapping renewal and exact expiration/start. HTTPS admin login, plan creation, grant/retry and active history validated. Existing identity, scheduling, QR and reminder suites passed. No actual entitlement granted outside synthetic tests, no payment or real deployment.
- Next: Stage 41 wallet ledger foundation; PRD requires explicit confirmation of wallet funding mechanism. No real charging/credit settlement or SMS until approved. Stage 34B still waits for required consent policy selection.

## Step 41 — SMS wallet ledger with verified-payment-only funding

- Verified clean remote base 12c9bddb2ef623adc7753dd3506b971b4ee017b2. Owner explicitly selected gateway-verified payment only (2026-12-21); no administrator manual credit. Added append-only rial ledger per business with monotonically increasing sequence, stable operation/payment source, immutable balance-after, checked arithmetic and business lock. Credits derive amount and business only from a persisted server-verified payment receipt; no public credit endpoint. Future authorized SMS worker can append idempotent debit only when sufficient funds. Unique gateway/reference and source/sequence constraints, positive amounts and nonnegative balances. Actual gateway verification adapter remains Stage 43 and is not activated.
- Additive SmsWalletLedger migration for verified payment receipts and ledger entries with restrictive FKs and composite business-payment constraint; no destructive Down. Previous synthetic subscription rows preserved. Added actual admin/provider wallet balance/history pages with owner scope and bounded pagination, exact integer rial values serialized as strings and formatted client-side with BigInt. No fabricated balance, manual credit, real payment or SMS.
- Locked restore/.NET build zero errors (existing local-only SQLite advisory), EF migration/snapshot consistent, Angular production build (existing QR CommonJS warnings) and 40/40 model/source tests default and Tehran. Actual PostgreSQL 17.12 integration: eight concurrent verified-payment credits created one entry, eight concurrent 300-rial debits on 1000-rial synthetic balance accepted three and rejected five, final balance 100, no negative or duplicate credit, cross-account read denied. HTTPS actual empty balance, admin/provider read, cross-tenant access, and no manual credit routes tested. Existing suites passed. No actual payments/SMS.
- Next: Stage 42 SMS provider adapter and durable sending; real SMS activation requires separate approval/config. Stage 43 gateway adapter, no purchase/real payment without explicit approval. Stage 34B still waits for confirmed consent policy.

## Step 34B — Approved customer-consent workflow (completed after independent stages)

- Verified clean remote base 7cbef38489fe40567f15ae0a5d636b949cb4eba1. Owner explicitly approved provider request + customer accept/reject/revoke on 2026-12-21. Provider submits canonical mobile; pending requests are idempotent and do not look up or bind an account. Customer sees matching requests upon verified registration/login, accepts only their own mobile/account, explicitly rejects or later revokes. Provider pending view exposes masked submitted number and state only (no private account profile or account-existence disclosure). Grant binds the verified account and authorized profile; revoked/denied cannot be silently re-opened by provider. Consent transition serialized by relationship row lock shared with booking/preferences/check-in/reminder flows, with actor/state/time audit events.
- Added additive ConsentAuditAndRejectedState migration: new audit table, broadened existing check constraint to include rejected while retaining every previously supported state, no data deletion, destructive Down blocked. Previous synthetic relationships preserved. Connected customer/provider profile links and Persian consent UI with explicit confirmation; accepted relationships appear in PostgreSQL operation panels, revoked are removed from scope. Past records remain; any former booking history is not deleted or silently cancelled. No real SMS or external invitation sent.
- Locked restore/.NET build zero errors (existing local-only SQLite advisory), EF model snapshot consistent, Angular production build and 40/40 model/source tests default and Tehran. Actual PostgreSQL 17.12 integration verified pending privacy, duplicate requests, account ownership, accept/reject/revoke and pre-registration request; actual HTTPS tested provider request, privacy, new customer registration, grant shows business, revoke hides it. Previous suites passed. No production migration/deployment.
- Stage 34 consent block resolved. Owner also selected Kavenegar as SMS provider; Stage 42 implement provider adapter without real send or secret in repository. API credentials must be external secure config; real activation/charges still require separate permission. Stage 43 only verified payment funds wallet per approved Stage 41 policy.

## Step 42A — Kavenegar transport adapter (no live send)

- Verified clean remote base 73a960539b7d318dd6f4488daaa77e36c3c4c5ef. Owner selected Kavenegar and provided credentials in conversation; no credential written to repository/config or logged, no authenticated provider request made. Implemented real HTTPS REST form protocol for verification lookup and SMS send from official vendor SDK examples. OTP uses configured approved template, normalized national receptor, exact six ASCII digits. Reminder adapter accepts configured sender and durable local operation ID. Acknowledgement requires successful status and positive provider message ID; malformed/rejected/unknown outcomes fail closed with sanitized errors and no blind retry. URI includes the provider key, so transport uses dedicated pooled direct HttpClient without factory URI logging/cookies/redirect or unsafe TLS bypass. Before live use, ensure monitoring does not export the Kavenegar URI; secure config only.
- OTP registration enabled only via explicit Kavenegar:OtpEnabled with Kavenegar:ApiKey and Kavenegar:OtpTemplate external secret config. Default disabled; no commercial charge, live SMS, external service configuration or real deployment. Sender and OTP template requested from owner. Reminder delivery transport exists but durable, wallet-reserved outbox integration remains Stage 42B; do not activate reminder sending yet. No migration or external dependencies.
- Locked restore/.NET build zero errors (existing local-only SQLite advisory), Angular production build and 40/40 model/source tests default and Tehran. Fake HTTP handler validated HTTPS vendor request/form, normalized phone, acknowledgement, rejection and unknown failure/no retry without network. Actual isolated PostgreSQL HTTPS identity/registration/booking/schedule/QR/subscription/wallet/consent regressions and Identity tests passed. No claim that real SMS was sent or delivered.
- Next: Stage 42B durable SMS sending and funds settlement, pending authorized real activation; Stage 43 gateway choice and verified-payment-only funding, then independent ticketing/admin/reporting stages. Sources: https://github.com/kavenegar/kavenegar-dotnet and https://github.com/kavenegar/kavenegar-php/blob/master/src/KavenegarApi.php.

## Step 44 — Central support ticketing (independent while external integrations gated)

- Verified clean remote base c214d49854ecea90ff07e000be65a348e7545f2e. Added PostgreSQL central support tickets for customer/provider requester in their original role, optional authorized business context, and central-admin-only oversight/reply. Requester and admin only can read/write the ticket; no customer-to-business direct chat. Idempotent request/message IDs, transactional create/reply/status changes and validation; open/in-progress/resolved/closed lifecycle, closed/resolved replies rejected, no silent reopening. Bounded query paging. No external messages or SMS.
- Added additive CentralSupportTickets migration for tickets/messages, unique idempotency indexes, role/entity references and restrictive FKs. Historical data preserved, destructive Down blocked. Connected Persian customer/provider profile links and central support pages plus dark admin support section. No production migration/deployment.
- Locked restore/.NET build zero errors (existing local-only SQLite advisory), EF migration/snapshot consistent, Angular production build (existing QR CommonJS warnings), 40/40 model/source tests default and Tehran. Actual PostgreSQL 17.12 integration verified requester/admin isolation, idempotent create/reply, admin resolves, requester closes, closed response rejected. Actual HTTPS verified provider create/retry, admin read/reply/resolve, unrelated customer denied. Existing QR, booking, wallet, consent, subscription and reminder regressions passed; additive upgrade preserved old synthetic relationships.
- Stage 42A Kavenegar adapter awaits template/sender, real sending approval; reminder wallet-reserved outbox remains pending. Stage 43 gateway choice/activation pending. Next independently approved Stage 45 reporting and Stage 46 administration.

## Step 45 — Actual administrative reports and dark dashboard

- Verified clean remote base 70e4b092889df0ca9312fcbcc26ff065a07108d1. Added admin-only PostgreSQL reporting summary (unique global customer accounts, businesses, visits, bookings, actual seven Tehran calendar-day series, statuses, cities and latest requests) using a repeatable-read snapshot. Scoped, bounded-paging operational record reports; admin views mask mobile numbers and omit provider private notes and notification bodies. CSV export uses actual loaded report data rather than invented statistics.
- Connected existing user-approved dark RTL Figma-based management dashboard and customer/business/service/visit/booking/notification list pages to authenticated production operations API. No redesign or new public sample routes; existing isolated local workspace remains unchanged. Categories, custom fields and default settings production mutations follow Stage 46. No new migration or production deployment.
- Locked restore/.NET build zero errors (existing local-only SQLite advisory), Angular production build (existing QR CommonJS warnings) and 40/40 source/model tests default and Tehran. Actual PostgreSQL 17.12 integration verified metrics against database, customer masking, report scope, and HTTPS admin-only access, valid pagination and private-note exclusion. Actual Chromium browser test against production-shaped HTTPS host with disposable synthetic PostgreSQL and server-validated synthetic admin session passed desktop 1440 and mobile 390 dashboard plus all six report routes with no horizontal overflow or page errors. Captured screenshots. Existing suites passed. No actual production data.
- Next: Stage 46 complete central management catalog/config CRUD and link business registration/catalog and visit flows to production. Stage 42B/43 still require real service configurations and permission before real transactions.

## Step 46A — Central administration catalog/configuration

- Verified clean remote base cb83db032b5f0902ad433919b356dcb570b65a8c. Connected PostgreSQL admin category create/edit, category-scoped dynamic field creation/versioned edits (prior definitions disabled and retained, no destructive snapshot changes), business service name/interval edits and configurable default reminder lead days. Catalog mutations require admin session, validated inputs and serialized category/field version writes. Provider catalog/field-definition reads available for subsequent production setup/visit workflows. The existing dark Persian management panel now reads and mutates these sections against production PostgreSQL; real admin logout added. No seeded categories, fields or arbitrary reminder defaults.
- Additive PlatformReminderDefaults migration stores explicitly configured global reminder lead days and audit actor/time. Existing synthetic field records preserved, destructive Down blocked. Individual customer preference overrides the global setting; without either, no default reminder duration invented. Existing internal reminder engine uses configured default only for a granted relationship without explicit preference. No real SMS or deployment.
- Locked restore/.NET build zero errors (existing local-only SQLite advisory), EF model/snapshot consistent, Angular production build and 40/40 source/model tests default and Tehran. Actual PostgreSQL/HTTPS verification for role isolation, duplicate category validation, field version/snapshot preservation, service edit and configured default. Actual production-shaped desktop/mobile Chromium admin report test and browser create category, reload, create field and persist default setting succeeded against isolated synthetic database. No real data.
- Next: Stage 46B production provider self-registration/business profile/catalog/visit workflow to remove reliance on local workspace for main service operations. Stage 42B and 43 real SMS/payment remain gated.

## Step 46B — Production provider onboarding and owned-business catalog

- Verified clean remote base 7b9a84fcb20ee4183a6a892048a57c3489129315. Added explicit OTP-verified provider self-registration alongside customer registration, reusing verified global account and granting only provider role (no admin or other business rights). Existing profiles are not overwritten on registration. Business owner can create/edit own verified profile with canonical owner, contact names, location and category; idempotent creation request and transaction ownership checks. Provider can select active centrally managed category and add own active recurring services with validated interval; changing category cannot strand active services.
- Additive BusinessProfileContactAndRequest migration adds contact first/last name and optional idempotency key with unique owner/request index; previous business rows preserved, destructive Down blocked. Connected existing Figma-based provider login/registration, profile, category, service and work schedule forms to authenticated production operations with selected business retained in application memory. No real SMS or admin provisioning.
- Locked restore/.NET build zero errors (existing local-only SQLite advisory), EF migration/snapshot consistent, Angular production build and 40/40 source/model tests default and Tehran. Actual PostgreSQL/HTTPS provider signup, role injection prevention, idempotent business creation, cross-owner denial, category/service writes and active-category protection passed. Browser tested actual production-shaped mobile provider form creation, category selection, service creation and dashboard; initial test locator corrected by adding accessible select label, final rerun passed. Existing suites and additive migration on prior synthetic data passed.
- Next: Stage 46C production customer portfolio and service visits (including immutable dynamic field snapshots) to complete the essential provider/customer workflow. Stage 42B/43 actual external delivery/payment remain pending authorization/config.

## Step 46C — Production service visits, dynamic fields and customer history

- Verified clean remote base 4434542dcb8032fc881d17c83530a330427f7496. Actual PostgreSQL provider client/history/visit API checks owned business and granted canonical customer relation under transaction lock. Validates active service, completed visit date (Tehran), optional manual next date, required/text/number/select field values using server-controlled definitions and Persian numeric normalization. New visit snapshots field ID/version/label/type/options, calculates baseline from service interval and preserves original interval on edit; edits use historic snapshot definitions without destroying history. Customer history returns authorized field label/value snapshots and never provider private notes.
- Additive VisitCreationRequest migration with unique per-business idempotency key, preserves prior synthetic visits, destructive Down blocked. Existing Figma-based provider customer/visit/history form and dashboards now use real PostgreSQL IDs and records; new customer uses approved consent request workflow; customer details show real visit snapshots. No external SMS, no production deployment.
- Locked restore/.NET build zero errors (existing local-only SQLite advisory), EF model snapshot consistent, Angular production build and 40/40 source/model tests default and Tehran. Actual PostgreSQL integration verified required/numeric validation, duplicate request, historic field version edit after catalog change, correct baseline and manual date, tenant/customer privacy. HTTPS actual saved visit/retry and provider history passed. Chromium mobile browser actual provider visit creation, field value persistence, reload/history, customer history and private note exclusion passed after accessible select labels and precise test locator correction. Existing suites passed.
- Next: Stage 47 available capacity alert, then design/PWA/security/release phases. Stage 42B external reminder wallet settlement and Stage 43 gateway still require approved config and activation; no external sends or payment.

## Step 47 — Opt-in available capacity notification

- Verified clean remote base 4db28a70a5e7915ea19db82a21db16e9f6c9e91a. Added customer opt-in watch for a specific granted business/service/date/time; validates the real schedule and current consent. Customers can stop watches; account/business/relationship locks serialize generation with bookings and consent. The internal worker checks actual capacity, creates one durable in-app notification per availability watch, expires past/revoked watches and does not reserve appointments or send SMS.
- Additive CapacityWatchAlerts migration adds watches with constraints and active-watch uniqueness; existing synthetic visits retained, destructive Down blocked. Connected existing Persian booking and notification panels to actual authorized API. No real external delivery.
- Locked restore/.NET build zero errors (existing local-only SQLite advisory), EF snapshot consistent, Angular production build and 40/40 Node tests default and Tehran. Actual PostgreSQL 17.12 integration verified full/available capacity, duplicate opt-in and concurrent one-shot alert; HTTPS opt-in/stop and other regression checks passed. Additive upgrade retained prior visits. No production deployment.
- Next: Stage 48 design alignment, Stage 49 PWA, then release validation. External SMS/payment activation remains gated; no secret in Git.

## Step 48A — Figma-aligned production dashboard pass (partial visual scope)

- Verified clean remote base f5e23ee7976566f224918dd04e258f51a3654e40. Read design context and screenshots for real customer/provider dashboard frames 2149:4838 and 2065:6421; inspected the owner-approved dark admin overview screenshot. Implemented reusable Persian weekly ring with the original downloaded Figma teal/coral ring and marker assets (local, no runtime temporary URLs), real Tehran date, weekly counts and today filter. Both panels now render more closely aligned real-data rows; provider uses brand header and floating navigation. No fictitious metrics or private customer photos. API returns the actual category label alongside the authorized business list using a server-side projection; no migration.
- Locked restore/.NET build zero errors (existing local-only SQLite advisory), Angular production builds, actual PostgreSQL operation/HTTPS role and category checks, Identity checks, 40/40 Node tests default and Tehran. Browser verification against isolated PostgreSQL with synthetic sessions checked both mobile widths 390/320, loaded assets, geometry, today filter and actual category. Existing admin dashboard/report routes passed 1440/390 browser check. Figma design audit documents pending exact licensed Dana font and remaining frame-by-frame verification; no complete visual signoff claimed.
- Next: Stage 49 installable secure PWA; then test/security/performance/release readiness. Real SMS/payment remain gated.

## Step 49 — Installable PWA and private-data cache boundaries

- Verified clean remote base 338cd7ac2b718a30375fc65d8171c93564f88676. Renamed manifest to the full product with Persian RTL metadata, customer/provider/admin shortcuts, existing brand icons and iOS home screen metadata. Browser-supported install prompt is user-triggered, dismissible, and never auto-installs. Angular update and unrecoverable-version notices require explicit reload so unsaved edits are not silently discarded.
- Registered the Angular worker at stability or five seconds; only versioned shell/static assets are cached, including original Figma week rings. Explicitly exclude API/health/OpenAPI/Swagger navigations and configure zero data groups. No offline writes or persisted authenticated responses, no service-worker background payment or SMS queue. Offline shell displays Persian connectivity notice and reconnects via live requests. No database or backend changes.
- Locked .NET restore/build and actual PostgreSQL operation, HTTPS authentication and identity regressions passed (existing local-only SQLite advisory). Angular production build and 40/40 Node tests default and Tehran passed. Actual Chromium production PWA over HTTPS and disposable PostgreSQL registered/controlled the page using the real service worker, verified manifest shortcuts/icons, actual cache keys (static assets only, no protected API), offline route shell, protected account/business responses unavailable offline, connectivity notice and online reload restored actual data. Native installation on a physical Android/iOS device not executed.
- Next: Stage 50 reproducible comprehensive backend/Angular/browser regression validation.

## Step 50 — Reproducible comprehensive release regression

- Verified clean remote base 9ab00db8268ede24ebbef39d500ec08cf064d8d7. Added `apps/backend/tests/verify-release.sh`, an explicitly opted-in, loopback-only synthetic PostgreSQL verification runner with three unique test databases retained for inspection (no database deletion), locked restores, backend/frontend builds, actual identity/PostgreSQL migration/concurrency checks, HTTPS application tests, both timezone model-test runs, and five real Chromium suites. Browser visit tests now provision a required synthetic field through real admin API rather than hidden manual setup. README documents exact usage; Python caches ignored. No application schema changes or Docker/Compose changes.
- Executed the full runner end-to-end successfully against isolated PostgreSQL 17.12 and Chromium. .NET build 0 errors, existing SQLite-only advisory (CVE-2025-6965, upgrade approval requested), database OTP concurrency checks passed, Operations constraints/locks/dedup/consent/wallet/booking/check-in/capacity passed, real HTTPS authentication/registration/operations passed. Angular production build and 40/40 Node model/source tests succeeded both default and Tehran. Browser customer/provider dashboard, admin reporting/catalog CRUD, provider visit/customer history, PWA offline/reconnect, provider profile/category/service creation all passed. Synthetic screenshot outputs recorded. Real external SMS/payment, device installation, production deployment and actual GitHub CI not validated by this local run.
- Next: Stage 51 security and privacy remediation, followed by performance and deployment readiness. Important release gates remain Stage 42B wallet-reserved real SMS and Stage 43 gateway, owner-approved configuration/activation, full design review, and remaining production operations.

## Step 51A — Security/privacy hardening and verification

- Verified clean remote base c7cd761cd3af11fc3ffb59f84204558b4c549049. Hardened CSV formula escaping for leading whitespace/Unicode control/fullwidth markers, explicitly clear private admin rows and transient identity state on logout/failed authorization, serialize admin logout versus refresh, and fail closed at startup if enabled Kavenegar OTP lacks PostgreSQL/key or valid credential configuration. No change to approved authentication policy, no live SMS or payment. Added regression checks for missing same-origin header, invalid outbound OTP config, actual cache headers and post-logout denial/absence of stale rows.
- GitHub Foundation on Step 50: web and backend successful, historical gitleaks job failed with four findings. Verified original findings exactly as two intercepted/synthetic test map values and two Figma file identifiers. Applied narrow exact historical fingerprints only, not disabling the scanner or any detection rule. Local official Gitleaks 8.24.3 full history scanned no other findings. npm production audit zero vulnerabilities.
- First full regression caught missing-key startup validation short-circuited by absent DB config; corrected ordering and reran entire release script. Final locked backend build 0 errors, actual PostgreSQL OTP/operations/HTTPS verified, Angular production build and 41/41 model/source tests default and Tehran; five real browser suites passed including no-store and post-logout privacy. No database migration or production data. See docs/security/RELEASE_SECURITY_REVIEW.md.
- Existing high SQLite-only CVE-2025-6965 remains an explicit release blocker pending approved major package update (no fixed 2.x); approval requested. No dependency upgrade or suppression performed. Continue independent Stage 52 performance, then deployment and operational readiness.

## Step 52 — Recurrence lookup and worker performance

- Verified clean remote base be31d951f7a04c605c63c21f1b27821c838452bd. GitHub Foundation for Step 51 now reports success including the secret scanner. Replace repeated grouped latest-obligation query with a deterministic correlated anti-join, retaining same business/service/relationship scope; directly revalidate one candidate inside lock rather than looping through every customer's history. Worker now uses provider-due/ID keyset paging. Added two non-destructive PostgreSQL indexes (RecurrenceLookupIndexes); generated rollback removes only the indexes, not records.
- Measured actual PostgreSQL 17.12 query with 20,000 synthetic visits in one group, five executions before and after the applied migration: median 6.639 ms to 0.079 ms for isolated latest lookup (~84×), index scan 20,000 rows to index-only scan one row; preserved 20,003 prior synthetic visits. Actual worker generated all 125 latest obligations across tied due dates and multiple pages once, 1,003 ms first pass, retry produced none. See docs/performance/RECURRENCE_LOOKUP.md. Not a real-world load guarantee.
- EF snapshot consistent, .NET build 0 errors (known local SQLite advisory pending major upgrade consent), actual PostgreSQL concurrency/identity/HTTPS regressions passed. First comprehensive run found an admin browser test filled an input before the initial async default loaded; corrected the test to wait for enabled save action. Final full release runner passed, 41/41 model/source tests default and Tehran, Angular build and all five Chromium suites. Worker rerun generated all 125 latest obligations in 1,128 ms. Next: Stage 53 Docker/CI/release infrastructure only, no production deployment.

## Step 53A — Release infrastructure and hosted CI validation

- Verified clean remote base 870f6afefaf219c52f40395d29099c3c58fe7b74. Added pinned multi-stage Angular/.NET 10 Dockerfile, source-only build context, non-root final runtime, release Compose stack with persistent private PostgreSQL, HTTPS certificate mounted read-only and credentials supplied only from external config. App exposes only loopback by default. Identity and operations migrations are explicit opt-in jobs, never automatic; external Kavenegar OTP and reminder worker are off. No deploy or real services.
- Production host now explicitly serves built Angular PWA from same HTTPS origin with revalidation of index/manifest/service-worker metadata; Swagger/OpenAPI and local workspace remain development-only. New GitHub release validation workflow runs full regression plus Docker build, Compose config and isolated non-root HTTPS shell check. No registry publication or deployment. Local machine has no Docker engine; exact registry image tags returned 200, YAML parsed and shell scripts syntax checked; actual container validation must be verified in hosted CI.
- Locked restore/.NET build zero errors (known SQLite high advisory pending approval), actual PostgreSQL operation, OTP, HTTPS and 125-obligation worker regressions passed, Angular build and 41/41 tests in default/Tehran. Full five Chromium suites passed now against the host actually configured ASPNETCORE_ENVIRONMENT=Production and Web__Root: HTTPS real product shell, protected data, absence of Swagger/OpenAPI, service-worker privacy and all panel scenarios. No new database migration.
- Next: verify hosted CI results for this commit and resolve any failures, then monitoring/backup recovery drill (Stage 54). No production deployment until approval and outstanding security/provider integration gates resolved.

## Step 54 — Operational health and backup recovery

- Verified clean remote base 8c8a859f2ffa1171ea45a60fefcafbf4051e42d7. Hosted Foundation and actual Docker build/Compose/non-root HTTPS container checks for Step 53 passed. Hosted full release regression found inaccurate browser online state after cached PWA navigation; implement uncached public status probe with bounded timeout and periodic reconnect retry, without private API caching. Local first candidate exposed a reconnect race; fixed retry and tested by deliberately simulating inaccurate navigator online flag. Production PWA browser test and both 41/41 model/source test runs passed final changes.
- Production readiness now verifies identity and operations EF migration histories as well as PostgreSQL connectivity; unmigrated synthetic DB returns 503 while liveness is 200, fully migrated synthetic production host ready. Development connectivity-only smoke contract remains. Add aggregate reminder worker Meter counters, histogram and last-success gauge, 0 identifying tags, real MeterListener checks. Existing JSON logs do not include reminder content. External monitoring destination/alerting not provisioned.
- Added explicit local/authorized PostgreSQL custom-format backup command with private file permissions and SHA-256 integrity, and non-destructive loopback synthetic-only restore drill into a unique new database. Actual PostgreSQL backup/restore verified both migration histories and deterministic row counts and digests for 17 tables, including 253 visits, 128 notifications, 4 wallet ledger entries and 1 synthetic verified receipt; no data deleted or overwritten. No production backup, no real data, no production deployment. Documented protected/encrypted backup storage requirements and recovery/monitoring setup.
- Locked .NET restore/build zero errors (known SQLite high advisory awaiting owner decision), actual PostgreSQL OTP/operations/HTTPS and aggregate metrics passed, full first local regression and all five browser suites passed before online-state adjustment; final focused production PWA and Angular build/model tests passed after adjustment. Hosted CI must re-run latest commit. No migration.
- Next: verify current CI, independent remaining SMS durable wallet outbox and payment gateway prep (external activation gated), then Stage 55/56 release candidate and final signoff. No external paid action without explicit approval.

## Step 42B — Durable Kavenegar reminder outbox and verified wallet reservation

- Verified clean remote base a00ea15f4d16e879c04e526e7fdbc2e9edd40818. Hosted Foundation and Release validation for Step 54 BOTH completed successfully, including Docker and comprehensive browser/PG tests. Added explicit default-off per-business customer SMS opt-in; disabling reminders clears opt-in. Real current reminder, granted relationship and cutover checks produce a unique durable claim only when sufficient verified-payment-funded available wallet balance exists. Hold funds before external I/O, one positive provider acknowledgement settles one ledger debit; ambiguous/crashed attempts remain held and never resend. The gated actual Kavenegar reminder worker is implemented but disabled in release/CI/test config. No external send, expense or credential stored. Single-message tariff must be approved and configured; long Unicode/multipart messages are skipped rather than inventing charges. Provider/admin sees reserved and available amount, latest delivery states and tracking IDs without message/phone. Positive provider-verified reconciliation still needs an operational procedure before real activation; never guess or manually credit.
- Additive SmsOutboxAndOptIn migration (SMS preference default false and delivery tracking table with uniqueness/constraints); destructive rollback blocked. Verified existing synthetic upgrade retained 253 visits and all prior customer SMS choices remain false. Actual concurrent PostgreSQL claim (six attempts -> one), explicit opt-in and cutover, reserved balance blocking overspend, unknown no retry, acceptance idempotency, opt-out and existing verified funding regressions passed. Tested real HTTPS preference opt-in/disable and fake Kavenegar transport without external network.
- External activation remains gated by owner: actual sender/template, charge/tariff, cutover, polling settings, provider reconciliation and explicit sending approval. Stage 43 gateway selection still outstanding; no actual-payment integration enabled. See docs/integrations/SMS_OUTBOX.md.
- Final full release runner after scoped delivery status and HTTPS consent updates: locked .NET restore/build zero errors (known SQLite high advisory), actual PostgreSQL operation/OTP/HTTPS tests, Angular build and 41/41 tests in default/Tehran, all five actual Chromium Production suites passed. No live SMS or payment.

## Step 43A — Provider-neutral verified payment settlement

- Verified clean remote base 14a42adff57a3478cd1ea8449aa4df8688cc01d8. Added server-side payment intent with immutable amount/rial, purpose, gateway/unique authority, unique verified reference, owner/request idempotency and optional subscription plan snapshot. Trusted verifier must return exact gateway/authority/amount/IRR currency and unique reference; browser callback alone cannot fund or grant. Atomically settle under business lock: verified wallet receipt and exactly one credit, or original purchased subscription snapshot and no wallet credit. Payment source distinguishes paid entitlement from central manual time grant. Added scoped read-only history in wallet panel; no public payment mutation endpoint and no registered real gateway.
- Additive VerifiedPaymentIntents migration creates intent storage and optional subscription payment-reference relation, no data deletion, destructive Down blocked. Actual upgrade preserved existing synthetic SMS delivery records. Actual PostgreSQL tests: wrong amount/authority/gateway/currency rejected, no unverified credit, six concurrent identical verified settlements one receipt/credit, duplicate reference rejected, subscription price/duration snapshot survives later plan edits, no wallet credit for subscriptions, owner/admin isolation. Actual HTTPS owned history read, foreign denied, attempted mutation 405. Synthetic verifier only, no real transactions.
- Final locked .NET restore/build zero errors (known local-only SQLite advisory), EF snapshot consistent, real PostgreSQL OTP/operations/HTTPS suite, Angular production build and 41/41 model/source tests default and Tehran, all five actual Chromium Production suites passed. No external gateway, payment or SMS activated.
- Stage 43B real gateway adapter/merchant credentials/configuration remain blocked on owner provider choice and approval. See docs/integrations/PAYMENT_SETTLEMENT.md. Next independent packaging hardening, beta candidate and release checklist.

## Step 51B — Production package excludes local workspace and SQLite

- Verified clean remote base 60f527da4268cfc346ece3e86f16531ab65ed8c0. Instead of changing the owner's fixed database stack or upgrading the major SQLite dependency without consent, separated production publish configuration from local development. `IncludeLocalWorkspace=false` compiles out LocalWorkspaceHost and Workspace source files, removes SQLite EF dependency, and omits appsettings.Development.json. Default development build remains compatible with original local data. Release lock separately pinned and used by Docker; actual published binary rejects local workspace activation even with explicit Development/legacy flags. No advisory suppression, no deletion of local source/data or new public routes.
- Actual locked restore for non-workspace graph zero advisories/warnings, production Release publish confirmed no SQLite managed/native library or package in dependency graph and no local development configuration. Actual negative startup check rejected local activation. Docker/CI check now inspects production dependency graph. Same approved .NET 10/Angular/PostgreSQL architecture. The original Debug/local-only high advisory remains visible and major upgrade still awaits owner approval only for development workspace, not carried in the deployable artifact.
- Full regression runner now additionally publishes the locked Release package and exercises all browser scenarios against that exact binary, plus Production empty-schema not-ready. No migration or external service activation.
- Final full runner passed: normal Debug locked build retains the existing local-only advisory, PostgreSQL OTP/operations/HTTPS suite passed, 41/41 Angular model/source tests default and Tehran, Angular production build, separate locked production restore/publish without warnings or SQLite, explicit local-mode rejection, and all five Chromium suites against the actual non-workspace Release binary. No external delivery.

## Step 55 — Versioned technical beta candidate

- Verified clean remote base 07da8396d01a7f244b7da74eeceda54e559f009f. Hosted Foundation and Release validation for Step 51B both succeeded, including actual container build and dependency exclusion. Added VERSION 1.0.0-beta.1, actual versioned .NET Release publish and Angular package, SHA-256 per-file inventory tied to Git commit/working-tree state and archive checksum. Package rejects SQLite, local configuration, private key or DB files and contains the built product plus deployment/recovery instructions. CI uploads tested archive without creating a public release or production deployment.
- Actual authenticated customer/provider profile now displays the verified account display name and masked own mobile, not a generic placeholder; admin sidebar displays real verified admin name, clears it on logout. No additional personally identifying fields exposed. Browser tested both actual named profiles with masked numbers; no real user data. No migration.
- Final comprehensive runner succeeded: Debug build with existing isolated-local SQLite advisory; actual PostgreSQL operation, OTP, HTTPS, durable SMS and payment verification tests; Angular build and 41/41 tests in default and Tehran; separately locked Release package without SQLite, no local mode, all five actual Chromium Production suites. Local versioned tar archive built after actual tests, 219 verified files with checksum and no key/DB files. It correctly marks source as uncommitted because pre-commit test; CI archive on pushed commit will record clean source.
- Technical beta package, not final production release: actual gateway choice/merchant config, SMS template/sender/tariff and real activation, approved initial admin provisioning, full visual/device signoff, real authorized environment and operational configuration remain gates. Next Stage 56 formal release preparation and truthful go/no-go.

## Step 56 — Formal release preparation and operator bootstrap

- Verified clean remote base d282dd6a4d7008545fc52e5e081a6f32cbdfe5ee. Hosted Foundation and Release validation for Step 55 both completed successfully; actual CI beta archive artifact 17445389546 and screenshot artifact 17445559123 for run 50822582961. Added audited one-time initial administrator CLI, separate from the public API; requires explicit operator opt-in, approved existing OTP-registered account and target DB, rejects unknown/no-opt-in accounts and any second admin, idempotent on same first account. No real administrator provisioned. Added additive singleton InitialAdminAudit migration, destructive rollback blocked. Verified existing synthetic upgrade retained prior payment intents.
- Versioned 1.0.0-beta.2 technical candidate and formal release checklist in docs/deployment/RELEASE_GATE.md, included in packaged artifact. Stage 56 is preparation only, NOT official production 1.0 signoff. No merge to main, deployment, actual customer data, real SMS or charge.
- Actual final full regression: locked Debug build 0 errors (known local-only dependency warning), PostgreSQL OTP/operations/HTTPS suite including SMS and payment core, 41/41 Angular tests default and Tehran, Angular build, actual locked production publish with no SQLite, production empty-schema readiness check, explicit local-workspace rejection. Synthetic operator-only admin CLI denied no approval/unregistered/second admin, created exactly one audited initial grant, idempotent rerun; five actual Chromium Production suites passed. Verified 220-file beta.2 archive and checksum, no private key/DB files, local precommit source state recorded; hosted CI must produce clean-source artifact for exact pushed commit.
- Remaining production gates: Kavenegar sender/template, approved tariff/cutover and reconciliation, actual sending approval; chosen gateway/merchant credentials/provider-specific adapter and authorized live payments; approved deployment environment/TLS/secrets/admin account and data/retention/signoff; completion of full visual and physical-device acceptance. Technical backend/frontend and operational package implemented and verified; version remains beta.2. Do not equate release preparation with production publication. Continue independent visual alignment where possible while waiting for owner inputs.

## Step 48B — Figma-aligned directory, visit and working-hours screens

- Verified remote base b0c1f96783c70847325da8c3f1aaac45edfb6440; its Foundation and Release validation succeeded, validated beta.2 artifact 17446827704 (run 50823614007).
- Inspected approved Figma nodes 2155:6115 (customer businesses), 2074:6829 (provider visit), 2047:8078 (working schedule), imported original bookmark and edit-hours SVGs. Implemented responsive two-column customer directory cards with actual business name/category/city, persistent bookmark state/filter, and accessible card navigation; collapsible provider working-hours editor and outlined visit form/next-due panel. No invented cover photos, ratings or customer data. Figma rate limit blocked subsequent frame review; complete visual signoff and licensed font remain pending.
- Added additive CustomerBusinessBookmarks migration, composite account/business key and scoped idempotent preference, with destructive rollback blocked. Real granted relationship required; pending relationships denied. No previous data deleted.
- Full actual release verification passed: locked .NET builds, PostgreSQL/HTTPS checks including granted/pending bookmark persistence, Angular build and 41/41 tests in default and Tehran, actual non-workspace Release publish and five Chromium suites; focused post-suite browser checks verified directory grid geometry, bookmark reload/filter, schedule edit asset and persisted schedule. 222-file beta.3 archive validated, no SQLite/private key/database files. Local source pre-commit; exact clean CI artifact must be verified after push.
- Next: close independent PRD gaps (admin-controlled SMS tariff, hierarchical catalog default service intervals, secure business photo), while external payment merchant selection, SMS configuration/reconciliation/approval, full design review and authorized production deployment remain blocked.

## Step 42C — Admin-managed SMS tariff and immutable charge revision

- Verified remote base acc1552d77e7815f3412365a4bbc8bdc1b1fbc7f. Hosted Foundation and Release validation both succeeded; beta.3 artifact 17448411884, run 50825628078.
- Implemented PRD administrator-configurable per-message price in actual SMS wallet panel; providers read current price, only verified admin can set it with HTTPS/same-origin header. Valid positive integer rial values are append-only revisions with actor and time, no seeded/default price. Persian digits supported at the UI boundary; exact string amounts avoid JS precision loss. No actual tariff selected on behalf of owner.
- New additive SmsTariffRevisions migration creates audit history and nullable composite delivery revision/charge foreign key; old delivery exact amounts remain valid. Destructive rollback blocked. Synthetic prior-schema upgrade preserved both existing SMS delivery rows, new tariff table empty.
- Actual dispatch claims obtain current revision under transaction and store exact charge. No tariff means no claim. Price changes never reprice earlier reserved or settled deliveries. Existing verified-only payment funding, consent, unknown-result hold and no automatic resend safeguards preserved. External integration still disabled. No real messages, payment or charge.
- Initial incremental build had stale Release package assets; restored Debug locked dependencies, then actual full verification passed. After adding explicit same-origin header protection, reran complete final verification: locked .NET builds (zero errors, existing local-only SQLite warnings), PostgreSQL tests for absent/invalid/foreign tariff, idempotent revisions, 300→500 synthetic tariff change with immutable earlier hold and exactly-once settlement; HTTPS admin save/read, provider denial, missing-header rejection. Angular build, 41/41 tests in default and Tehran, actual Release without SQLite and all five Chromium suites passed, including Persian-digit price entry and reload. Beta.4 222-file archive verified; exact clean CI artifact pending.
- Next: admin category hierarchy and configurable default recurrence interval, then remaining independent PRD/design gaps. Real Kavenegar configuration/sender/template/tariff approval and reconciliation, actual merchant gateway and production signoff still gated.

## Step 46D — PRD catalog hierarchy and default service recurrence

- Verified clean remote base 92c417a3e575711f5fc779fe32e0d4e168eae6c5; both hosted workflows succeeded, beta.4 artifact 17448749709, run 50826989662.
- Admin catalog now supports actual main categories and subcategories, optional explicit default recurrence interval (1–3650 days, never seeded), and edit/read in the dark admin panel. Server serializes hierarchy writes, rejects self-parent, grandchild and moving roots with children, preserves existing globally unique names and name-only update compatibility. Provider sees parent/child labels and actual category default prefilled, can override it, or must enter an interval when none is set; server also resolves default if omitted. Existing service recurrence never changes from later category edits; idempotent retry preserves original service interval.
- Additive CategoryRecurrenceDefaults migration: nullable column and range check, no destructive changes. Prior synthetic DB upgraded successfully retaining both categories, no default guessed.
- Initial full runner backend + Angular/model checks passed; browser selector had two matches (new parent option plus table cell), corrected test selector, then reran final full regression. Locked .NET build 0 errors (known dev-only SQLite advisory), actual PostgreSQL tests hierarchy validation, explicit/omitted defaults and existing service snapshot, HTTPS mutations, Angular build and 41/41 tests in default and Tehran, actual Release without SQLite and all five Chromium suites passed. Browser verified admin child creation and provider default 45 days, explicit override 30 days. Verified beta.5 archive inventory 222 files with checksum.
- Next: secure business profile cover upload and real customer directory photo; remaining Figma/device review and explicit external provider/payment/production activation still gated.

## Step 48C — Real, consent-scoped business cover image

- Verified clean remote base e6947c6b4cc2ca553f0f2784c5e0f0b733f2289e. Both hosted workflows succeeded; beta.5 artifact 17450120839 (run 50828162641).
- Provider can upload an actual business photo after saving the profile. Only the authenticated owner may submit JPEG/PNG bytes with HTTPS/write header; server limits input to 4 MiB, dimensions to 4096 and 12 million pixels, at most two concurrent decodes per host, validates the signature/codec and fully decodes a single raster. Fresh JPEG (max 1024 px and 1 MiB) replaces the current cover, removes original metadata/filename/trailing bytes and normalizes orientation. Invalid replacement preserves the previous image. SkiaSharp 4.159.0 and Linux runtime assets pinned in both backend lockfiles; publish retains upstream MIT/third-party notices and omits unnecessary Windows native debug symbols, not runtime libraries. No paid storage or real customer data.
- Additive BusinessProfilePhotos migration: one current photo per business, restrictive FK and byte-length constraint; destructive rollback blocked. Prior-schema synthetic migration preserved existing business row with no seeded photo. Business list projects presence only; owner/customer fetch separate JPEG, customer access requires current granted relationship, pending/revoked/foreign denied; private no-store, same-origin resource policy and nosniff. Customer directory and detail cover show actual uploaded photo only, initial/gradient fallback otherwise. No rating or photo fabricated in product.
- Full local verification: locked .NET restore/build zero errors (existing local-only SQLite warnings), PostgreSQL & HTTPS including SVG/spoofed/oversized/dimension rejection, invalid replacement preservation, consent/revocation and metadata stripping; Angular build, 41/41 tests in default and Tehran, actual Release without SQLite and five Chromium suites (provider upload/reload and real customer photo at mobile widths) passed. 241-file beta.6 archive validated (104 MiB compressed). Additional focused authenticated valid JPEG then PNG replacement test passed. Backup/restore first tried operations-only disposable DB, missing separate identity history; corrected to combined auth DB, verified both histories and 23 tables including 4 photo rows with identical whole-row digests, no overwrite. New production dependency restore without reported advisories.
- Next: verified Kavenegar local-ID reconciliation preparation and remaining independent PRD/design/release review. No actual provider delivery/payment/deployment; external authorization, full Figma review and physical devices still pending.
