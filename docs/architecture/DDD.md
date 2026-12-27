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

## Migration approach

Keep old public namespaces, EF entity identities and persisted values stable.
The existing operations entities/rules and PostgreSQL use cases are now physically
organized into their bounded-context Domain/Infrastructure folders; the Identity
OTP use case and its value objects have Application/Domain folders. Type names,
namespace and EF metadata are unchanged. Introduce explicit ports as write slices evolve.
Legacy application handlers currently in the PostgreSQL module remain
transactional use cases and must be extracted incrementally, not relabeled as
fully isolated. Existing UI entrypoints remain compatible. Pure catalog, recurrence, booking/time,
customer/provider, identity and relationship models were moved to domain folders;
booking and reminder/inbox UI live in their own bounded contexts, WebSocket transport
in booking infrastructure, and admin read projections in application. New work
extracts remaining pure rules and service ports by feature. CI verifies pure
domain/application dependency rules for the new slice in addition to
real database/browser tests. No destructive migration is part of this
architecture restructuring. Migrations for new business features are additive.
