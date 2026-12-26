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
