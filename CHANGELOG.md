# Changelog

## Stage 64 — capacity, relationship QR and notification domain boundaries

- Capacity watches own creation, stop, expiry and one-shot fulfillment; no alert for a slot that has already started. QR issuance uses purpose-specific shared policies and domain factories; existing atomic redemption and consent protections remain. Notification construction and pagination now use context-owned domain/application logic, while read marking and outbox deduplication stay atomic. No migration or wire change.

## Stage 63 — QR detector reliability hotfix

- Fixed actual ZXing finder-pattern failures: primary perspective-aware scan now retries its checksum-validated aligned QR decoder on the same frame after ordinary decoding failure. Both check-in and invitation preserve native capture and explicit server-side authorization/consent. The exact existing library resolution is explicit; deterministic frame and real camera rejection coverage added.

## Stage 63 — Commerce and scheduling use cases, administration UX and camera acceptance

- Commerce wallet ledger, entitlement snapshots, tariff revisions and sandbox checkout terminal behavior now use domain-owned transitions, and schedule changes use a typed application use case and domain-owned interval/holiday lifecycle; preserved existing transactional storage and public routes.
- Admin grouped navigation now supports Persian/Arabic normalization, result count, group search, keyboard focus/clear, mobile menu reopen and breadcrumbs. Customer/provider inboxes distinguish loading, unavailable/retry and empty/filtered states.
- Added real Chromium virtual-camera regression for both check-in and invitation QR, including native permission denial, stream disposal, explicit customer consent, and replay guard. Invitation scan can capture a result during an inbox refresh without issuing a write. Physical Android/iOS acceptance remains separate; no live SMS/Push/payment.

## Stage 62 — Customer business profile and membership

- Discovery cards open registered public business profiles; customer requests membership explicitly and the owner approves or rejects. Existing provider invitation and QR consent stay separate.
- Additive membership direction and scoped durable notifications and role-scoped postcommit membership WebSocket invalidation; nonmember details remain minimal, pending/rejected/revoked access stays blocked.

## Stage 61 — Context-owned DDD boundaries

- Ten independently compiled operational Domain/Application pairs and pure recurrence/duration shared kernel; existing Identity boundary and API host retained.
- Nonpublic domain setters and aggregate transitions exercised by production adapters; context use cases used by actual HTTP endpoints, including separately owned administration defaults.
- No migration, route or external package version change.

## Unreleased

- Split the .NET executable Host into independently compiled Domain, Application, HTTP, infrastructure/composition, notification and local acceptance projects. Scoped adapters register by context; the release excludes the SQLite workspace assembly. Existing API and database contracts remain unchanged.

- Reworked provider business-profile editing: square photo above the business name, tap-to-open photo actions, hidden image picker, owner-confirmed deletion in SQLite and PostgreSQL, and map-only location selection.
- Unified operational page styling and responsive forms across customer, provider and admin; consistent success/error/loading feedback, clearer notification states, accessible navigation contrast, styled subscription/wallet/support pages, and more readable desktop admin tables.

- Added independent deployable customer, provider and admin Angular PWA projects and HTTPS panel gateways; fixed future calendar and occupied-slot UX with service-specific duration and exact hourly/day/Persian month/year recurrence.
- Added authenticated booking WebSocket invalidation and durable bilateral status notifications; configurable appointment reminder lead with internal inbox, consented SMS outbox and optional device Web Push. Reorganized domain entities and feature adapters by bounded context while retaining schema and API compatibility.

- Added customer seven-day recent booking history and modernized the responsive dark administration dashboard; introduced a domain/application read port and feature-based frontend layers.

- Changed provider recurrence and slot duration to one full-width clickable Persian scroll field, removing the separate numeric input and chooser.

- Unified operational action and status design across the Angular panels, redesigned provider service management, and added Persian scroll-based recurrence, slot duration and work-hour selection.

- Added a customer dashboard preview with sample appointments, search and a today filter.

- Added local Swagger UI and a PostgreSQL management preview.

- Added Iranian mobile number format validation to the versioned identity API.

- Added live API and database readiness feedback to the Angular preview.

- Made the Angular admin shell installable as a Persian RTL PWA.

- Added the API development foundation with liveness, PostgreSQL readiness,
  Problem Details and a development OpenAPI endpoint.
- Added Persian RTL foundations for the Angular admin and the Flutter customer
  and business apps.


### Step 02 — Design preview expansion

- Added partial interactive customer/provider previews and a separate Figma reference gallery.


### Step 03

- Corrected RTL navigation arrows and expanded customer/provider preview routes.


### Step 04

- Expanded customer appointment details, review preview and request state filters.


### Step 05

- Added customer Persian calendar and local booking, service details and history previews.


### Step 06

- Added local customer appointment management, reminder settings and support ticket previews.


### Step 07

- Added interactive provider client and service visit previews with date validation and RTL navigation.


### Step 08

- Added provider booking, wallet, reviews and schedule previews and Jalali visit date selection.


### Step 09

- Refined provider onboarding, setup, dashboard and local chat previews.


### Step 10

- Added provisional local admin workspace and refined shared customer visuals.


### Step 11

- Unified Persian date selection, shared RTL SVG navigation and customer dashboard geometry.
- Connected local admin category, service and field previews to provider visit forms, with field snapshots in history.
- Moved optional artwork to lazy caching and added a Figma export audit inventory and preview model checks.


### Step 12

- Improved admin page typing, shared native modal and bottom sheet, narrow viewport controls and frame review navigation. Extracted screen metadata and frame gallery from the shared preview.


### Step 13

- Improved preview state continuity, extracted work-hour and bookmark validation, restored dialog focus and added browser acceptance tooling.
- Split the shared preview into six standalone feature groups while preserving route URLs.

### Step 14

- Replaced category-only customer discovery with independent business cards, search, category filters, session-local bookmarks, business-specific information and sample weekly opening hours.
- Unified customer dashboard, visits, bookings and reviews around business identity; added contextual actions, sample unread indicator and revised customer navigation.
- Added source artwork and a labeled illustrative map from the latest customer export, lazy cached by the PWA, and expanded model/browser acceptance coverage.

### Step 15

- Replaced customer detail map illustration with an opt-in interactive Iran map, independent synthetic business coordinates, pan/zoom, attribution and offline/error handling.
- Added shared provider registration/edit map picker, Persian manual coordinate input and session-local business location draft.
- Added optional pinned Neshan SDK adapter/configuration, OpenStreetMap preview fallback, map documentation, model checks and controlled browser scenarios. No service credentials or third-party SDK binaries included.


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

- Connect existing customer/provider login screens to development demo sessions; prefer locally installed B Yekan.

## Step 22 — Provider setup integration
- Persist demo business profile and category; connect existing provider setup/edit and service screens to server with explicit errors and business selection.

- Step 23: persistent demo customer mobiles and business-scoped visit history with automatic due dates.

### Step 24 — Connected provider dashboard and visit fields

- Connected provider dashboard customer/visit counts, upcoming and recent visits, business selection and refresh to the development SQLite demo API.
- Added persistent category-scoped field creation in the demo admin panel and server-validated visit field snapshots; existing visits are preserved.
- Added a loopback demo API regression script. Booking and wallet remain preview-only.

### Step 25 — Connected customer panel

- Connected the existing customer dashboard, related-business directory and service history to the development SQLite demo API.
- Scoped reads and per-business enabled settings to the single synthetic customer account; excluded private provider notes and other customer records.
- Added persisted business activation, Jalali dates, category/search filters, and loading/error/empty states. Booking, reviews and bookmarks remain unconnected.

## Step 26 — Customer due-date preferences
- Persist customer weekdays and optional per-visit date override in the isolated demo, compute suggested and effective due dates server-side and connect existing Persian customer screens.
- Add authorization, preference, reset and persistence API regression checks.

## Step 27 — Work schedule
- Persist per-business weekly hours and holiday exceptions and validate work intervals and rest.
- Connect the existing provider schedule screen and add regression API checks.

## Step 28 — Bookings
- Connect customer booking, change/cancel and provider approval/rejection/cancellation to persistent demo records, with availability and overlap validation.
- Store booking transition history and cover lifecycle, isolation, conflicting slots and simultaneous requests.

## Step 29 — Internal alerts and reminders
- Add customer/provider notifications from booking events, persisted read status and configurable internal visit reminders with deduplication.
- Add notification screens and role, preference and persistence tests.

## Step 30 — PerTime administration
- Add responsive Figma-inspired dark admin panel at /admin with real database counts, activity charts, booking/status and city reports, nine database-backed management sections, CSV and catalog editing.
- Add admin-only endpoints, default reminder preferences, role/record and connected browser acceptance tests.

## Step 31 — Unified product portal
- Present three PerTime panels through stable product routes; remove exposed sample/preview and direct-chat routes.
- Use the workspace API namespace, retain local database compatibility, remove simulated local OTP success, add real session profile/logout and connected browser acceptance.

## Step 32 — PostgreSQL persistence
- Add dependency-free operations domain, EF PostgreSQL schema and initial additive migration with scoped foreign keys and data constraints.
- Add explicit local migration command and PostgreSQL persistence regression suite; preserve previous data and migrations.

## Step 33A — Session persistence foundation (partial)
- Add opaque account-session persistence, revocation and expiry checks with existing account-role membership.
- Align stored mobile canonical format with Identity and preserve Stage 32 account/relationship rows through a verified non-destructive conversion. OTP/session activation remains approval-gated.

## Step 33B — Approved account authentication
- Wire server-side six-digit OTP issue/verification to existing-role sessions, authenticated profile and logout, secure cookie and rate limits. Retain attempt counts across resends.
- Connect the three access flows, preserve Persian Figma-based layout, add HTTPS integration checks with synthetic delivery only. Live SMS and production operations adapters remain disabled/pending.

## Step 34A — Unique customer registration
- Add explicit OTP-verified customer account creation with transactional unique-mobile registration and safe role grant; existing profile names remain unchanged.
- Connect the customer registration form and HTTPS/PostgreSQL concurrent-registration tests. Consent workflow remains pending its required approval.

## Step 35A — Scoped operational read API
- Add role, ownership and granted-consent predicates to PostgreSQL business, customer, visit and booking reads.
- Expose authenticated bounded-paging read endpoints without leaking provider notes or unrelated customer identifiers. Add live PostgreSQL and HTTPS isolation tests. Relationship mutations and production UI adapters remain pending.

## Step 36A — Recurring services and production dashboard reads
- Calculate one active recurring obligation per granted relationship/active service using the latest visit, preferred weekdays and a valid account-specific override.
- Connect authenticated PostgreSQL reads to customer and business dashboard surfaces, retain local workspace, limit pagination and avoid fabricated totals or successful writes. Add calendar and tenant recurrence checks.

## Step 36B — Production recurring preference changes
- Persist customer-selected preferred weekdays, enablement and lead time plus visit override/reset through authenticated PostgreSQL APIs, locking and rechecking the granted relationship within the write transaction.
- Connect the existing Persian preference and due-date editor; verify with HTTPS and PostgreSQL success, invalid input and revoked/pending access tests.

## Step 37A — Internal reminder background worker
- Generate persistent, deduplicated internal recurring due-date notifications with consent, preference and latest-visit checks, opt-in periodic background execution and safe retry.
- Connect authenticated customer notification list/read state and Persian UI. Actual PostgreSQL concurrency and hosted worker checks; no external SMS.

## Step 38A — Production booking lifecycle
- Add authenticated provider/customer booking mutation API, working-hour/holiday validation, globally scoped customer overlap prevention, per-business configurable capacity with transaction locks and atomic booking audit events.
- Add non-destructive PostgreSQL capacity migration (default one; prevent capacity reduction below active demand) and real concurrent PostgreSQL/HTTPS checks.

## Step 38B — Connected booking forms
- Connect the existing Persian customer/provider booking and capacity forms to authenticated production operations, including UUID handling, Jalali date selection and scoped booking display labels; retain local workspace behavior.

## Step 38C — PostgreSQL schedule management
- Connect the existing Persian work-hour and holiday form to authorized production schedule APIs, rejecting changes that break existing active bookings.
- Add active flags for non-destructive schedule/holiday removal, retain old entries and test actual database migration and booking constraints.

## Step 39 — Secure QR check-in
- Add short-lived, business-scoped, one-time QR grants and atomic redemption with hashed token persistence and consent/role checks; additive check-in audit migration.
- Add customer/provider Persian QR screens with local image encoding, camera scanning/manual fallback and actual database/HTTPS/QR image round-trip tests. No external delivery.

## Step 40 — Subscription plans
- Add configurable plan catalog and time-limited, auditable admin-recorded entitlements with idempotent renewals and price/duration snapshots.
- Connect admin plan management and provider subscription history to PostgreSQL; no arbitrary seeded prices, actual payment or business suspension.

## Step 41 — SMS wallet ledger
- Add verified-payment-only funding foundation and append-only per-business rial ledger, idempotent credits/debits, nonnegative balance, exact string-valued money and scoped audit views.
- Connect admin/provider wallet history. No manual credit, payment gateway activation or real SMS.

## Step 34B — Approved customer consent
- Add provider request and explicit customer grant/reject/revoke, privacy-preserving pending state and audit trail. Connect consent management UI, restrict approved operational scopes, preserve data and test actual PostgreSQL/HTTPS workflows.

## Step 42A — Kavenegar transport
- Add Kavenegar HTTPS OTP and reminder transport with external secret configuration, vendor acknowledgement validation, safe errors/no blind retry, disabled-by-default OTP registration.
- Test using synthetic fake HTTP handler only; real sending and wallet-reserved reminder processing not activated.

## Step 44 — Central support ticketing
- Add authenticated requester/admin ticket list, create, reply and status lifecycle with PostgreSQL audit history, access isolation and retry-safe requests.
- Connect Persian customer/provider support and central admin support pages; no direct customer-business chat or external messages.

## Step 45 — PostgreSQL management reporting
- Connect the existing dark RTL admin dashboard to actual aggregate reporting and scoped operational lists with bounded queries, masked customer mobile and no private provider notes.
- Add desktop/mobile Chromium acceptance for production-shaped admin reporting against disposable PostgreSQL.

## Step 46A — Central admin catalog management
- Wire actual PostgreSQL category, versioned field, service interval and configured reminder defaults into the dark RTL management panel. Preserve historical field versions and retain existing data.
- Add real browser catalog/default setting persistence and PostgreSQL/HTTPS access checks.

## Step 46B — Provider onboarding and owned business
- Add explicit provider OTP registration without privileged role grant, idempotent scoped business profile creation, category selection and service management.
- Connect existing Persian provider setup forms, additive profile migration and actual PostgreSQL/HTTPS/mobile browser verification.

## Step 46C — Production service records
- Connect provider customer list, visit registration/edit and history to real PostgreSQL with exact tenant consent and idempotent creation; store historical server-controlled dynamic field snapshots, automatic baseline due and valid overrides.
- Connect customer service history fields without provider private notes; verify with production-shaped mobile browser and real PostgreSQL/HTTPS tests.

## Step 47 — Available capacity notifications
- Add tenant- and consent-scoped opt-in capacity watches, durable one-shot in-app alerts using actual schedule and booking capacity, and explicit stop/expiry.
- Connect existing customer booking and notification panels, additive PostgreSQL persistence and concurrent integration checks; no automatic booking or SMS.

## Step 48A — Production dashboard Figma alignment
- Use locally exported Figma weekly ring/marker assets and live weekly totals, Tehran date and today filter in both customer and provider panels; adjust card layout and navigation.
- Show actual business category labels from scoped PostgreSQL API and verify production-shaped browser layouts; document remaining full-frame fidelity work.

## Step 49 — Product PWA installation and offline boundary
- Make the Persian product installable with three panel shortcuts, install/reload controls and offline notice.
- Cache only the versioned static app shell and artwork; exclude protected APIs and test offline/reconnect with the actual service worker in Chromium.

## Step 50 — Full integration and browser verification
- Add a repeatable, isolated full regression runner covering database OTP, actual PostgreSQL operation and HTTPS authorization tests, Angular build/models and five production-shaped Chromium suites.
- Provision synthetic browser test fields through the actual API, document setup and keep temporary Python artifacts out of Git.

## Step 51A — Security and privacy hardening
- Harden CSV text encoding, logout/transient account state cleanup, and fail-closed enabled OTP configuration.
- Add real privacy and write-guard regressions; document dependency findings and exact verified historical scanner false positives without disabling detection.

## Step 52 — Recurrence performance
- Use latest-row anti-join, targeted revalidation, worker keyset paging and two additive PostgreSQL indexes, retaining tenant and consent gates.
- Verify multi-page reminder deduplication and record before/after measured synthetic lookup performance.

## Step 53A — Release build and CI infrastructure
- Serve the compiled PWA and real API from one production HTTPS origin; add pinned multi-stage non-root container, separate release Compose configuration and explicit migration jobs.
- Add hosted full PostgreSQL/Chromium regression and container build checks without publication or deployment. Verify actual production-shaped host locally.

## Step 54 — Operational readiness and recovery
- Verify production database migrations in readiness checks; add privacy-safe reminder metrics.
- Add explicitly authorized private backup and non-destructive synthetic restore drill, verify actual restored row digests and schema history.
- Fix inaccurate browser online state with uncached status probe and reconnect retry, preserving private-data cache boundaries.

## Step 42B — Durable SMS reminder delivery and wallet hold
- Add explicit SMS opt-in, current consent/recurrence/cutover checks, durable unique outbox claim and available-balance reservation.
- Wire gated Kavenegar dispatch with exactly-once acknowledged debit settlement, unknown-outcome hold/no retry, and scoped delivery status and reserved/available wallet UI. No external activation or billing.

## Step 43A — Verified payment settlement core
- Add server-side payment intents with immutable authorized amount/plan, unique gateway authority/reference, exact verifier checks and atomic wallet/paid-subscription settlement.
- Add real scoped read-only payment history and paid entitlement source; no public mutation, external gateway or live transaction.

## Step 51B — Production binary dependency isolation
- Compile local SQLite workspace out of the production package and pin a separate Release dependency lock.
- Verify actual publish contents and binary rejection of local activation; run production browser acceptance against the compiled release binary.

## Step 55 — Versioned beta candidate
- Build verified production API/PWA archive version 1.0.0-beta.1 with Git source metadata, per-file digests, archive checksum and deployment instructions; publish only CI artifact, not production release.
- Show actual authenticated profile name and masked own mobile, and actual admin name; verify profile browser flows.

## Step 56 — Formal release readiness (beta.2)
- Add one-time operator-only audited initial administrator bootstrap for an existing verified account; no public role grant or actual production provisioning.
- Verify protected bootstrap flow on disposable PostgreSQL and publish the technical beta.2 candidate package with explicit official-release go/no-go checklist.

## Step 48B — Real business directory and Figma working-hours/visit details
- Align customer business cards with approved Figma layout and persist account-scoped saved businesses in PostgreSQL.
- Reuse original bookmark and schedule-edit assets, align collapsible schedule and visit fields; verify responsive geometry and actual persistence.
- Bump technical candidate to beta.3; no official publication.

## Step 42C — Real SMS tariff management
- Add administrator-only tariff revisions and provider read-only price; accept Persian-digit input and persist positive integer rial amounts in PostgreSQL.
- Snapshot exact price on each durable claim, fail closed without a configured tariff and preserve historical holds/settlements.
- Verify additive migration and full regression; beta.4 technical package, no live SMS or payment.

## Step 46D — Catalog hierarchy and real default recurrence
- Manage main categories/subcategories and optional default recurrence days in the admin panel; reject cycles and deeper hierarchy.
- Show real hierarchy/default when providers create services, with explicit override and no retroactive interval changes.
- Add non-destructive migration and verify full release regression; beta.5 candidate.

## Step 48C — Secure real business cover images
- Allow owner-only JPEG/PNG upload with bounded decoding, server-side JPEG re-encoding, stripped metadata and persisted cover.
- Show actual uploaded cover on consent-scoped customer directory/detail; no caching of private image responses.
- Add non-destructive PostgreSQL migration, restore verification and updated locked runtime package; beta.6.

## Step 42D — Read-only SMS status reconciliation
- Add default-off Kavenegar local-ID status lookup and durable throttling for uncertain claims, with exact positive evidence and atomic idempotent debit; no resend or ambiguous release.
- Expose scoped latest status in the SMS wallet panel; retain unsupported/invalid/expired outcomes for investigation.
- Add non-destructive migration and verify full release regression; beta.7 technical candidate.

## Step 48D — Customer directory and reminder controls
- Filter by actual main category and display next due date; persist mute/unmute without requiring a guessed lead.
- Show actual weekly work hours/holidays and pause nonessential recurring/capacity alerts while muted; re-enable SMS only with explicit opt-in.
- Non-destructive lead override migration and full regression; beta.8.

## Step 43B — Test gateway for wallet and subscription
- Add isolated opt-in test checkout with success/failure, immutable server-side decision/verification and actual return result.
- Prevent sandbox activation in Production or use of synthetic wallet funds for live SMS; retain existing gateway-only policy.
- Verify actual HTTPS production and Staging browser flows, concurrency and no-charge failure; beta.9 technical package.

## Step 48E — Consistent Persian typography
- Remove B Yekan/Dana overrides and prefer installed IranSans across all three panels; self-host OFL Vazirmatn as temporary fallback until authorized IranSans webfont is supplied.
- Cache the fallback font and original license with the PWA shell; verify responsive font rendering and full checkout regression, beta.10.

## Step 48F — Private licensed-font build support
- Provide an explicit, separate Angular build for authorized IranSans regular/bold WOFF or WOFF2 and the project-specific license notice. Exclude input files from Git and normal Docker/CI; cache the privately built fonts and notice offline.
- Fail closed on missing or invalid font containers or missing license notice. The standard build retains the OFL fallback; no commercial font file is published.

## Stage 33C / 48G / acceptance data — Owner-directed delivery changes
- Prefer the approved self-hosted Vazirmatn and remove the splash-click gate; all three portal entry buttons open sign-in immediately.
- Explicit isolated Staging/Development authentication issues the real six-digit challenge, autofills its code on the confirmation screen, and creates a unique canonical mobile account after confirmation. Separate password administrator uses externally configured credentials and the seeded admin identity, with production fail-closed checks.
- Add a guarded, transactional synthetic PostgreSQL dataset for automotive, beauty and medical services, with actual consent, history, booking and working-hour records. No externally sent messages, real data or fabricated financial entries.
- Package a local acceptance runner with the actual built product. No destructive migration or production release.

## Stage 33D — Separate frontend/backend development connection
- Replace the fixed legacy proxy with an environment-configurable same-origin HTTPS dev proxy for API and health requests; the normal backend launch profile now starts the real API on the matching default port, without automatically enabling the SQLite workspace.
- Keep secure cookies and local-only test authentication intact; include separate-process Windows/Linux startup instructions.
- Hosted regression runs PostgreSQL itself on loopback to satisfy the independent seed safety check, not a Docker bridge mapping.

## Stage 33E — One-click local acceptance startup
- Default source Development profile starts a dedicated local PostgreSQL acceptance database, applies existing migrations, seeds fictional records idempotently and generates a private OTP key. No shell setup for the default ports.
- Use an existing configured native loopback PostgreSQL server or a dedicated owned local Docker container with private random credentials. The owner-designated test administrator is a Debug-only salted verifier, not a plaintext password.
- Automatic setup and seed resource are not compiled into Release. Production remains fail-closed and external SMS/payments are disabled.

## Stage 33F — Temporary local SQLite acceptance per owner
- Default Debug profile uses an isolated persistent SQLite file, no Docker/PostgreSQL startup; real local OTP verification, unique accounts and configured administrator, scoped synthetic business data.
- Upgrade local-only SQLite native bundle to patched SQLite 3.53.4; Release PostgreSQL dependency graph remains unchanged.
- Preserve the full PostgreSQL acceptance profile separately and explicitly distinguish available local workflows.

## Stage 33G — Independent local panel sessions and OTP retry
- Remove request throttling and the resend delay only from the isolated Debug SQLite acceptance host; retain six-digit codes, expiry, attempt checks and one-time consumption. Bind each local challenge to its mobile and panel.
- Issue separate protected 24-hour cookies for customer, provider and admin. Select the cookie by the current panel without granting any new authorization. Preserve other panels on logout and redirect an already signed-in local user back to their dashboard.
- Add a recoverable navigation-error state and local route guards; retain production PostgreSQL rate limits and data.

## Stage 34C / 48H — Membership flow and panel usability
- Align admin form labels, inputs, category save/edit/cancel controls and table actions with consistent 44px control height; keep responsive RTL stacking. Use compact 13px logout labels with accessible target size for all three panels.
- Remove unrelated categories from the new provider visit form. Derive the category and its dynamic fields from the chosen owned service, preserving historical field snapshots. Enforce configured business/service category consistency in SQLite.
- Connect the temporary SQLite local acceptance to provider membership requests, explicit mobile-account customer accept/reject/revoke, masked pending requests and scoped client/visit/booking access. Preserve existing records with an additive consent table and backfill of the explicitly consented seed. No actual SMS or automatic membership without consent.
- Add actual SQLite API/browser membership, provider category and UI control geometry checks, and tighten the production privacy browser assertion to wait for the customer view and check its actual API.

## Stage 34C follow-up — Preserve existing local customer labels
- Reuse the pre-existing local client on consent without replacing its saved name. Verify the name and visit history persist after revoke and restart.
- The browser regression performs supplementary API mutations through the browser's own HTTPS fetch transport instead of Playwright's separate Node API client; no write retry. This avoids stale proxy-socket artifacts while still testing the real origin and cookies.

### Stage 48I / 34D — Local business appointment scenario

- Private one-time SQLite import for barber and vehicle-maintenance provider accounts with distinct service catalogs, seven-day schedules, required vehicle visit details, and pending consent invitations. Personal phone numbers stay outside source control.
- SQLite-backed normalized business profile photos, scope-checked reads and owner uploads, Figma-derived customer cards/detail, and visible opening hours.
- Replace generic fixture account labels with realistic fictional Persian names without replacing manually edited names or visit history.

### Stage 48J / 34E / 38D / 39B / 46E — Local panel feedback

- Reworked RTL membership cards and form spacing; persisting consent decisions now also persists role-scoped internal notifications, including recovery of prior decisions. Notification navigation is selected correctly, with centered envelope icons and a real unread indicator.
- Booking uses scoped free time intervals, sensible editable start/end suggestions and Persian time controls; existing server-side capacity and conflict checks remain authoritative.
- SQLite acceptance supports business-bound, two-minute, digest-only, one-time QR check-in with ownership and active-consent validation.
- SQLite administrator can create/edit a business attached to a verified provider, choose its actual category, and manage its category fields. Business table separates category from registration status. Provider can add/deactivate/reactivate services in SQLite and PostgreSQL while keeping prior bookings and visits.

### Stage 48K / 46F — Provider catalog and first-use guidance

- Refined the provider services and category screens for narrow RTL layouts, separating business category, bookable service and optional visit fields.
- In the local SQLite panel, inactive offers no longer block a category change. Explicitly deactivate incompatible active offers first; historical visits and bookings are retained.
- Manage service-specific optional fields and adjust eligible services in the local provider panel. Category defaults still come from the administrator; visit snapshots keep their historical values.
- Added first-use, skippable guides with actual actions for customer and provider panels, accessible again from the dashboard.
- Use stable ISO date attributes in browser regressions instead of matching localized Jalali display text.

- Updated the PostgreSQL provider browser check to verify saved hours with the Persian morning/noon labels shown in the schedule.

### Stage 33H — Independent PostgreSQL panel sessions

- Customer, provider and admin can stay signed in concurrently on the PostgreSQL-backed site. Reopening or signing out affects only the selected panel, with no change to OTP, authorization or session lifetime.

- Updated the automatic PostgreSQL startup smoke test to verify the independent-session capability without relying on JSON property order.

### Stage 46G — Central PostgreSQL business management

- Enable real admin business creation/editing in PostgreSQL, with existing verified provider ownership, active category selection, explicit field-definition link, masked owner mobile and actual active service counts.
- Prevent owner transfers, duplicate central registration and category switches that conflict with active offers; retain existing service history, visits and bookings.

### Stage 46H — PostgreSQL provider service editing and optional fields

- Enable real provider service editing and service-specific optional text, numeric and select fields. Changes affect new visits only; booked names and existing visit snapshots/intervals remain protected.
- Add separate PostgreSQL service field and snapshot tables, with service-bound foreign keys and central category field precedence. The shared Persian services/visit UI supports both PostgreSQL and local SQLite.


### Stage 45B — Central financial and SMS reporting

- Add administrator-only PostgreSQL reporting, Tehran-calendar ranges and paged SMS attempts, with verified wallet funding and purchased subscriptions separated by gateway.
- Keep exact Rial strings, current balances and unresolved reservations separate from interval-based settled SMS debits; label sandbox payments explicitly and avoid claiming handset delivery, revenue or profit.
- Provide responsive Persian dashboard views and a summary CSV, without exposing recipient mobile, message text, payment references or gateway credentials. SQLite shows an explicit unavailable state.


### Stage 48L — Align customer and provider screens with the supplied Figma PDFs

- Rework the actual connected mobile dashboards, brand header, four-tab navigation, profile hero and menu, directory, business identity, provider catalog and compact schedules using the owner's `Provider.pdf` and `end user.pdf` references.
- Add fast date selection and live availability-driven hour tiles, retaining precise time controls and existing booking protections. Style real booking records, notifications, wallet and QR flows without copying full-screen exports or fabricated data.
- Keep the approved six-digit OTP, existing real permissions, history, consent, guide and server data. No database or backend changes; admin uses its separate approved design.

### Stage 33I / 42E / 38D — Four-digit login and bookable business time slots

- Adopt the owner's four-digit login OTP on the shared server challenge and Kavenegar VerifyLookup adapter, and match the four-field Angular form. Preserve the existing production expiry, attempt ceilings, cooldown, source rate limits and independent panel sessions.
- Return authoritative whole appointment slots aligned to each working interval, using a business-owned duration of 5–240 minutes (default 60). Customer selects a single pressed-state start-time button; no manual start/end inputs for new bookings or rescheduling. Retain prior appointment intervals and approval eligibility.
- Add a non-destructive PostgreSQL booking-duration column with default and constraint, and persist the duration in the existing local SQLite work-schedule JSON. Preserve prior consent, capacity, holiday and conflict checks.
- Retain dedicated synthetic mobile captures in the hosted CI artifact for review. Actual Kavenegar credentials/template and authorized live sending remain separate release gates.
- Stabilize the mobile screenshot regression by asserting the selected notifications route and text separately from its variable unread badge.

### Stage 48M — Customer business explorer and final profile logout action

- Place the existing role-specific logout button after all the account menu items in both customer and provider profiles.
- Discover registered businesses with active memberships first, then other eligible businesses. Use bounded server-side pages, automatic scrolling, accessible continuation and skeletons, search and categories; keep member-only access and existing consent requirements.
- Correct the local booking instructions to describe the actual single-button slot UI.

### Stage 34E / 39C / 48N — Expanded local test fixtures and QR membership invitation

- Add a versioned, genuinely persisted, local SQLite-only fictional acceptance catalog with valid Iranian mobile formats, natural Persian names, diverse registered businesses/services, overlapping granted relationships, pending invitations, valid visits and time-slot appointments. Preserve prior private fixture and all existing records; skip occupied identifiers and unknown required field values rather than changing data or bypassing validation.
- Provider creates an opaque, two-minute, business-scoped, one-time QR invitation; authenticated customer scans or enters it, submits a pending relationship request, and explicitly confirms or rejects membership separately. Additive PostgreSQL table and local SQLite table, digest-only token, atomic redemption, rotation, expiry, scope and replay protections. Existing acceptance/check-in QR remains independent.
- Validate the Iranian mobile format in the provider invitation form and on the server; verify formatted Persian/Arabic digits, invalid inputs, expired/wrong-purpose codes, tenant isolation and consent.

## Stage 33J — Real SMS manual entry

- Default local SQLite sign-in consumes actual four-digit Kavenegar SMS when the private ignored root configuration is present; no automatic code fill or plaintext response. Standard send and explicit VerifyLookup modes, sender optional for standard send, fail closed on provider/transport errors, no fallback. Tests use explicitly opted-in isolated fixtures and manually fill the received test code. Production PostgreSQL remains explicitly configured, secure role/session behavior unchanged. No schema change or actual SMS send.

## Stage 33K — Isolated OTP restored for local development

- Default .NET Debug Development profiles use backend-generated four-digit OTP without external SMS or private API keys; customer/provider verification fields autofill only when the server explicitly advertises isolated authentication. Resending uses the new challenge, and confirmation remains mandatory. Real SMS and production verification remain manual with no returned code. No schema change.

## Stage 48O — OpenStreetMap business location

- Use the existing lightweight interactive OpenStreetMap renderer exclusively, with no paid SDK or key, no background tile download and visible attribution. Providers save optional business coordinates; consenting customers see the persisted position in connected business details. Missing coordinates do not create a false venue marker. Existing public discovery does not disclose coordinates or private addresses.

## Stage 48P — Provider category, landing and one-time guide

- Responsive category tiles and a distinct active-category summary; only the persisted category is selected. A modal confirms activity changes and exposes the prior services' active/inactive states and explicit state controls, retaining the existing backend validation and historical records.
- Separate public provider introduction at /provider and /provider/onboarding, with round accessible indicators, no inner-panel back link to it, and start/skip leading to login. Profile settings return to profile; registration steps retain the selected business and return to the previous setup step without looping into the introduction.
- Show the role-specific guide automatically on first presentation only. Persist a versioned per-account/per-role browser preference using a one-way digest of the authenticated opaque ID; manual reopen never clears it. No token, mobile, raw ID, or new server-side preference is stored.

- Booking UI additionally checks own active overlapping appointments; browser regression verifies the exact server availability response following creation.

- Retain the selected service/date after creating a reservation; clear the selection and refresh occupied and free slots.

- Wait for actual Jalali calendar cells before navigating months during browser regression.

- Verify realtime same-origin and foreign-origin handshakes using the same authenticated synthetic role cookie; no server behavior changed.

- Assert the exact fail-closed Origin rejection at the applicable authentication or endpoint layer.

## Stage 58 — Application boundaries

- Extracted typed application contracts from legacy backend services, moved production read queries behind adapters, and shared booking transition rules across PostgreSQL and local SQLite.
- Separated Angular routed feature workflows from HTTP infrastructure; preserved the three panel entrypoints and existing UI/API contracts.
- Added source dependency, scoped DI, domain transition and pure use-case verification. No schema or dependency changes.

### Stage 65 — separate central-login presentation branch
- Added opt-in isolated PerTime/Imbria SSO via a separate confidential OIDC client, explicit local fixture bindings, panel-specific grants, server-only bounded session checks and safe central sign-in UI.
- Added a reproducible local CorePlatform/PerTime presentation and acceptance runner, with a branch-specific CI workflow. Existing local/default authentication and release deployment are unchanged.
