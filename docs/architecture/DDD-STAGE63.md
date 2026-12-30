# Stage 63 — Commerce and work-schedule domain behavior

This refinement extends ADR 0006, preserving the existing modular monolith,
explicit Domain/Application assemblies, public HTTP contracts and database
schema. Ownership/consent checks, business row-locks, durable SMS reservations,
provider verification and atomic persistence remain in the transaction adapter.

## Actual execution paths

- **Commerce wallet ledger:** `WalletLedger.Append` consumes the transaction's
  last ledger entry and outstanding durable holds. It validates movement shape,
  prevents unwarranted credits, overspending and checked-integer overflow, and
  returns a new append-only entry without mutating its predecessor. The adapter
  still verifies a server-side receipt and serializes by business; replay is
  checked against the exact existing movement. An internal debit never trusts
  a wallet amount submitted by an HTTP client.
- **Commercial entitlements:** both verified settlement and administrator grants
  build a `BusinessSubscription.Record` from immutable price/plan snapshots and
  the locked latest subscription expiry; verified grants require an exact
  positive paid intent identity. The sandbox gateway aggregate decides a single
  terminal outcome against the matching intent, including terminal payment
  failure. Tariff revisions are created through explicit domain behavior.
- **Commerce application:** `WalletUseCases` owns page/tariff command validation,
  and `SandboxCheckoutUseCases` validates checkout purpose, amount shape and
  terminal decision before persistence. The sandbox command is registered only
  behind the existing approved sandbox feature gate. The adapter still owns
  actor/business authorization and remains the final authority; no gateway is
  enabled or payment accepted merely because input validation succeeded.
- **Bookings:** `ScheduleUseCases` validates proposed days, holidays and booking
  duration before invoking the typed schedule port. `WorkInterval` and
  `Holiday` own identity-preserving creation, updates and deactivation. The
  adapter revalidates input and checks every future live booking against the
  proposed schedule under the existing lock before applying mutations.

Database-free checks exercise domain transitions, invalid inputs, hold and
overflow rules, exact payment identity, explicit use-case dispatch and
architecture source/DI guards. Existing PostgreSQL and HTTPS regression suites
continue exercising real concurrency, settlement, schedule, tenant authorization,
and synthetic sandbox behavior. No migration or external integration is required.

The remaining SQL compare-and-set and upsert operations are intentionally
transactional adapter mechanisms. This is not a claim that every low-level
projection or legacy local SQLite operation has a separate rich aggregate, or
that the modular monolith has become independently deployed microservices.

## Stage 63 local verification

- The source architecture checker and `git diff --check` passed. Comparison
  of all 130 HTTP literal route patterns matched the Stage 62 source exactly;
  no schema, migration or package-lock changes.
- All changed Domain/Application projects, PostgreSQL, HTTP, Hosting, API
  and both test projects compiled in dependency order with the locked
  .NET 10.0.100 SDK, zero errors and the existing unread AdminCatalog
  parameter warning only. A separate direct Roslyn pure-aggregate run also
  passed on the actual compiled context assemblies.
- Final native PostgreSQL 17.12 fixture (four isolated loopback test databases)
  completed Identity OTP, full Operations, actual HTTPS Authentication and
  separate Sandbox authentication (all exit 0). The Operations suite applied
  migrations twice with no pending migration, checked wallet concurrency and
  holds, verified-payment settlement, immutable entitlement renewal, schedule
  preservation/booking races, 125/125 recurring obligations, consent/QR,
  notifications and other existing guards. Compiled application boundary
  validation verified 33 scoped ports and actual endpoint-linked handlers.
  No real SMS/payment/push, no production data.
