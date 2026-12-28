# ADR 0006 — Context-owned Domain and Application assemblies

- **Decision:** PerTime remains a single modular-monolith deployment; each operational bounded context now compiles independently, with explicit aggregate behavior and application contracts.
- **Supersedes:** the single operational Domain and Application assemblies described by ADR 0005, while retaining its host/adapter direction and deployment boundary.

## Context and decision

The approved stage-60 system separates the executable, HTTP, delivery, PostgreSQL, local SQLite, Domain and Application. Its operational context names nevertheless lived inside only two assemblies, so folder boundaries did not prevent direct cross-context use. This refinement creates ten context-specific Domain + Application project pairs (**Accounts, Administration, Bookings, Businesses, Catalog, Commerce, Notifications, Relationships, Support, Visits**) alongside the already-independent Identity pair. Each application directly references its owning domain. `PerTime.Operations` and `PerTime.Operations.Domain` are source-free integration manifests preserving existing adapter project references; no context may reference either manifest. Existing CLR namespaces/types retained for EF entity identity, snapshot and migration compatibility. There is no separate runtime host, DB transaction coordinator, service mesh or breaking wire change.

A small pure shared kernel consists of the existing recurrence value/calculation and booking duration bounds. A domain can reference only this kernel where needed. Explicit directed Application dependencies permit Businesses to use the Visits recurrence projection and Notifications to use Visits recurrence projection and Booking/Commerce outcome contracts; dependency cycles are forbidden. They do not import concrete aggregate state from another domain. The transaction adapter is deliberately integrated across contexts to retain row locks, foreign-key constraints, idempotency, ledger holds, and atomic durable notification writes. A later infrastructure split requires transactional consistency redesign, not a cosmetic file relocation.

## Aggregate / use-case map

| Context | Aggregate behavior and value policy | Application entry |
|---|---|---|
| Identity | OTP digest/lifetime/challenge policy unchanged | OtpLogin and authenticated identity adapter |
| Accounts | Canonical account registration and absolute session issuance | VerifiedAccountAccess |
| Administration | Validated reminder-default singleton; admin authorization and atomic upsert | PlatformReminderUseCases, AdministrationQueries; settings now owned by Administration instead of Catalog |
| Bookings | Booking request, state transition under explicit availability result, immutable identity and event semantics | BookingCommands and recent-booking query, plus local booking commands |
| Businesses | Profile canonical text and map coordinate pair | BusinessProfileCommands |
| Catalog | Category hierarchy-local revision, service recurrence/duration constraints | CatalogCommands |
| Commerce | Plan revision, immutable verified payment authority/proof, terminal/replay rules | SubscriptionUseCases; settlement remains a locked transactional port |
| Notifications | Durable SMS acknowledgement proof transition, appointment preference policy | AppointmentReminderUseCases; delivery jobs keep typed ports |
| Relationships | Pending/accepted/rejected/revoked consent, verified binding and replay | ConsentUseCases |
| Support | Ticket open/reply/close lifecycle and immutable message identity | SupportUseCases |
| Visits | Visit recurrence snapshot with preserved provider override; field snapshot policies | VisitUseCases |

Operational entities do not expose public setters. Internal setters remain available only to the same context and explicitly named PostgreSQL and synthetic database-check friend assemblies for EF materialization, remaining transactional writes, and tests of database constraints. This is not permission for Application/HTTP to bypass aggregate operations. Representative mutation paths invoke the aggregate; internal row-locks, ledger/SQL CAS and projection queries remain in Infrastructure. It is not claimed that every legacy persistence column or every SQLite-only workflow is already a rich aggregate. Local acceptance continues using its deliberately separate IDs and existing shared booking lifecycle; it remains absent from Release.

## Verification and release policy

`apps/backend/tests/check-architecture.py` guards the precise reference graph, package-free pure projects, source-free manifests, domain accessor boundaries, adapter direction and representative actual HTTP use-case references. The compiled architecture check validates root/handler assembly ownership, no publicly writable root state and real DI wiring. Database-free aggregate checks exercise invalid and valid transitions and actual port dispatch; existing native PostgreSQL, HTTP and SQLite acceptance tests verify transactions/tenant authorization. Release validation requires every domain/application DLL and rejects SQLite and local workspace dependencies. Existing EF migrations and route templates must remain untouched. No provider, production data or financial action is authorized by this decision.
