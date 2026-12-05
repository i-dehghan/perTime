# Database design

Proposed MVP model: global users, businesses and business memberships, customers
and tenant-scoped business customers, catalog categories and services, versioned
field definitions, visits, reminders, notifications, outbox records and wallet
ledger entries.

Use tenant-qualified relationships to prevent cross-tenant references and
authorize each resource server-side. Store instants in UTC and retain the business
time-zone identifier for scheduling. Record financial changes in an auditable
ledger with unique idempotency keys. Visit records reference the field definition
version used at capture. Phase 0 verifies connectivity without creating a schema.
