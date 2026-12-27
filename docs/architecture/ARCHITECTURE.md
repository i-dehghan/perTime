# PerTime architecture

PerTime is an API-first .NET modular monolith with an authoritative PostgreSQL
operations store and a separately isolated Debug SQLite acceptance adapter.
The host owns HTTP authentication, routing, configuration, observability and
composition. Identity and Operations have provider-independent domain
assemblies; the PostgreSQL projects implement persistence and transactional
handlers. The Operations source is grouped into bounded contexts: Accounts,
Businesses, Catalog, Relationships, Visits, Bookings, Notifications, Commerce,
Support and Administration. Existing namespaces/EF identities remain stable.
Application ports and typed read models now separate production HTTP endpoints
and workers from concrete provider adapters. Account access and booking
commands orchestrate through ports; shared domain policies remain pure.
Transaction-critical persistence stays within scoped adapters. The local SQLite
booking flow also has its own typed port and application command.

Three independent Angular PWA applications share semantic tokens and portable
domain models but have separate entrypoints, route registries, manifests and
optional HTTPS edge hosts. The combined local developer portal remains.
Frontend bounded-context folders separate pure domain/application workflows,
typed infrastructure adapters and UI. See [DDD boundaries](DDD.md)
and [independent panel deployment](../deployment/INDEPENDENT_PANELS.md).

Critical state changes are transactionally checked in the database with
tenant/consent scoping. Booking notifications persist alongside committed
events; HTTPS WebSocket hints invalidate authorized read models, never carry
private booking details. Appointment reminders, recurrence, SMS wallet and
Web Push use durable state and explicit permission, deduplication and guarded
external delivery. Production integrations remain configuration-dependent.
