# Database design

Proposed MVP model: global users, businesses and business memberships, customers
and tenant-scoped business customers, catalog categories and services, versioned
field definitions, visits, reminders, notifications, outbox records and wallet
ledger entries.

Use tenant-qualified relationships to prevent cross-tenant references and
authorize each resource server-side. Store instants in UTC and retain the business
time-zone identifier for scheduling. Record financial changes in an auditable
ledger with unique idempotency keys. Visit records reference the field definition
version used at capture. Phase 0 verifies connectivity. Identity introduces the first additive schema
migration under `identity`.

`identity.otp_challenges` keeps a single current challenge per keyed destination
digest. The database stores a separate keyed code digest, the issuance, expiry
and resend timestamps, the failed-attempt count, and a consumed flag. The
destination key and a conditional upsert serialize issuance and resends.
Verification locks the matching row in a transaction and persists the attempt
or consumption before returning. Indices support lookup by challenge ID and
future expiration-based retention. The table stores neither mobile numbers nor
OTP plaintext. The application supplies the same protected key to each instance.
