# PerTime architecture

PerTime is an API-first .NET modular monolith with an authoritative PostgreSQL
operations store and a separately isolated Debug SQLite acceptance adapter.
The host owns HTTP authentication, routing, configuration, observability and
composition. Identity and Operations have provider-independent domain
assemblies; the PostgreSQL projects implement persistence and transactional
handlers. The Operations source is grouped into bounded contexts: Accounts,
Businesses, Catalog, Relationships, Visits, Bookings, Notifications, Commerce,
Support and Administration. Existing namespaces/EF identities remain stable.
New application slices use explicit use-case ports and adapters rather than
allowing views or HTTP endpoints to own business rules.

Three independent Angular PWA applications share semantic tokens and portable
domain models but have separate entrypoints, route registries, manifests and
optional HTTPS edge hosts. The combined local developer portal remains.
Frontend bounded-context folders separate pure domain/application logic,
infrastructure clients and UI. See [DDD boundaries and incremental refactor](DDD.md)
and [independent panel deployment](../deployment/INDEPENDENT_PANELS.md).

Critical state changes are transactionally checked in the database with
tenant/consent scoping. Booking notifications persist alongside committed
events; HTTPS WebSocket hints invalidate authorized read models, never carry
private booking details. Appointment reminders, recurrence, SMS wallet and
Web Push use durable state and explicit permission, deduplication and guarded
external delivery. Production integrations remain configuration-dependent.
