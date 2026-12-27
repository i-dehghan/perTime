# Architecture

The API host owns configuration, observability and HTTP composition. Planned MVP
module boundaries are Identity and Access Control, Businesses, Customers,
Catalog, Dynamic Fields, Visits, Reminders, Notifications and Wallet. Domain code
will remain independent of infrastructure. Persist reminders and notification
outbox records atomically, and deduplicate downstream delivery. Clients use
versioned DTO contracts. Scheduling, Booking, Reviews, Chat, Support and Analytics
are roadmap modules.

See [DDD bounded-context boundaries and incremental refactor](DDD.md).
