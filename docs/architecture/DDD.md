# Domain-driven modular monolith | PerTime

This is a staged refactor of the existing .NET/Angular system, not a rewrite or a
microservice migration. Logical module and application boundaries preserve the
approved database, existing endpoint contracts and tenant isolation.

## Context map

| Bounded context | Owns | Public integration |
|---|---|---|
| Identity & Access | verified accounts, role, OTP, sessions | authenticated role/account, no role chosen by client |
| Businesses & Catalog | businesses, categories, offered services, fields | business/service IDs and versioned read DTOs |
| Customer Relationships | consent, membership, invitations | scoped granted relationship |
| Visits & Recurrence | immutable visit snapshots, recurrence and due overrides | recurrence obligation / due time |
| Booking & Schedule | opening intervals, duration, capacity, appointments, transitions | availability, booking commands and read models |
| Notifications | appointment/recurrence reminders, recipient inbox, delivery state | committed event or durable scheduled work |
| Commerce | subscriptions, payments, SMS wallet and ledger | verified settlement and usage authorization |
| Support | tickets and messages | scoped support operations |

## Dependency direction

Backend: pure domain models, value objects and rules have no EF, SQL, HTTP or
provider dependency. Application port/use case accepts an authenticated scope
and domain value. PostgreSQL and the isolated SQLite adapter implement the
read/write ports. The API host validates identity/role and transports DTOs;
the composition root provides adapters. Data and API remain in one modular
monolith. Use transactions, outbox records and idempotent handlers instead of
a direct remote-provider call inside an aggregate transaction. The new
recent-booking slice demonstrates the dependency direction concretely:
`Bookings/Application/RecentCustomerBookings` -> `Bookings/Domain/RecentBookingWindow`
(application depends on domain), with PG and Debug SQLite read adapters.
No account/tenant supplied by the caller is trusted.

Frontend: features are scoped to customer/provider/admin and shared domain
capabilities. New slices use `domain/` (plain TS types/rules),
`application/` (use cases and ports, no DOM/Angular/HTTP),
`infrastructure/` (typed adapters) and `ui/` (Angular standalone views,
signals and lifecycle). For example `customer/recent-bookings` only depends on
its read port in the use case, while the infrastructure uses the existing
role-aware HTTP APIs. Views don't invent domain data or recalculate server
authorization/capacity. Server-generated Tehran windows and appointments are
authoritative.

## Stage 58: application contracts and orchestration

The production host now resolves **feature-specific application ports**, not
concrete PostgreSQL use-case handlers or EF queries. The pure Operations module
owns the typed contracts and public read/result DTOs for the existing handlers.
The host composition registers the adapters. `IOperationsReadQueries`,
`IBusinessDiscoveryQueries`, `INotificationInbox` and `IAccountDirectory` move
previous HTTP-layer database projections into scoped persistence adapters.
`VerifiedAccountAccess` orchestrates verified account/session issuance; booking
commands publish only the change returned after a successful transactional write.
`BookingLifecycle` is shared by PostgreSQL and the isolated SQLite booking store
for valid actions, state transitions and idempotent repeats. Scheduling,
visit-field validation, support ticket transitions and reminder timing have pure
policies. No EF migration, persisted entity identity, DB constraint or API route
is changed by these boundaries.

The local acceptance booking endpoints specifically depend on
`ILocalBookingOperations` and `LocalBookingCommands`; `WorkspaceBookingStore`
contains the existing SQLite scoping, SQL, locks and durable audit event.
A separate local change publisher forwards the post-commit hint. The API obtains
actor scope from authenticated role claims rather than inputs. This local contract
uses deliberately distinct integer resource IDs and is not interchangeable with
production GUIDs. Other legacy acceptance-only routes are isolated from the
production artifact; they are not asserted to have the same complete extraction.

The Angular customer, provider and admin panels use typed feature ports for
booking, identity, customer/provider workflows, relationships, catalog, admin,
commerce, support and notifications. Application and domain code can be tested
without activating the Angular runtime; infrastructure mediates navigation-independent
HTTP contract adaptation, while UI manages forms, signals, layout and lifecycle.
The backend still decides tenant visibility, capacity and state validity.

## Boundaries and verification

- `apps/backend/tests/check-architecture.py` forbids provider/ORM dependencies in
  pure layers and production endpoint/worker regressions, and checks the local
  booking transport/store separation. The application architecture suite verifies
  actual scoped DI registration and pure account/booking orchestration.
- `PerTime.Operations.Checks --domain-only` executes domain policies with no DB,
  including 80 booking state/role/action/slot combinations and local post-commit
  event handling. Full tests additionally use real isolated PostgreSQL/SQLite.
- Frontend tests guard the dependency graph and execute pure application use cases
  with fake ports, followed by actual Angular and browser acceptance.

See [ADR 0004](../adr/0004-application-ports-and-bounded-contexts.md) for the
context map and rationale. Storage adapters retain transactional implementation
where needed to preserve consistency; this is a modular monolith, not a fully
split assembly-per-context or microservice architecture. Existing debug-only
legacy acceptance and design tooling are distinct from production runtime.

## Stage 60: enforceable assembly boundaries

The executable Host now only composes the platform. Domain and Application are
separate .NET projects for Identity and Operations; HTTP, notification
adapters, the push protocol, composition and local SQLite are physically
separate assemblies. The local adapter is excluded from production by a
conditional project reference, not merely by hiding routes. See
[ADR 0005](../adr/0005-executable-host-and-assembly-boundaries.md) for the
project graph and explicit remaining limitations.

## Stage 61: bounded contexts are independently compiled

Each of the ten operational contexts now owns a Domain and Application project at
`Modules/Operations/<Context>/PerTime.Operations.<Context>.<Layer>`. Identity already
has separate projects. The prior Operations assemblies are source-free integration
manifests. A pure shared kernel contains recurrence and appointment-duration value
policy; the only explicit cross-context Application dependencies are documented in
[ADR 0006](../adr/0006-context-owned-domain-and-application.md), and tested against the
exact project graph. Public aggregate setters are no longer available to HTTP or
Application. Actual endpoint commands drive aggregate validation/mutation inside the
transactional adapter; e.g., booking reschedule, consent grant/revoke, support lifecycle,
commercial payment proof, and durable SMS acknowledgement all preserve their existing
transactional consistency and replay protection. Shared PG storage remains intentional.
Context assemblies are not independent services, and legacy local-only adapter and
atomic SQL paths are not passed off as fully decomposed rich aggregates.


## Stage 63: domain-owned money and work schedule

See [DDD Stage 63](DDD-STAGE63.md) for the actual wallet append, verified entitlement, sandbox terminal decision, SMS tariff and work-interval/holiday behavior now enforced through the existing transaction adapters and typed application use cases. No migration or cross-context coupling added.

## Stage 64: capacity, relationship QR and notifications

See [DDD Stage 64](DDD-STAGE64.md) for the actual capacity-watch lifecycle,
purpose-specific QR issue/application policy, shared SQLite code format, durable
notification construction and bounded inbox use cases. Atomic PostgreSQL and
SQLite consumption, read marking, and scheduled outbox deduplication remain
database-controlled. Existing authorization, contracts and migration history
are unchanged.
