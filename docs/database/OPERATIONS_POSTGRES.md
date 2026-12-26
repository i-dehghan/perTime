# PerTime operations persistence (Stage 32)

Domain entities are independent of EF in PerTime.Operations; EF mapping and
migrations are in PerTime.Operations.Postgres. Operations uses schema `pertime`
and independent migration history `__PerTimeOperationsMigrationsHistory`, so
existing OTP challenge migrations and local SQLite data are unaffected.

## Tables and invariants

- accounts, account_roles: canonical unique mobile, role vocabulary; no account
  provisioning or role granting in this stage.
- categories, businesses, customer_relationships, business_services: account
  ownership, consent state, per-business mobile and account uniqueness, category
  relationships and service interval bounds.
- field_definitions, visits, visit_field_values: versioned field definitions and
  immutable-in-application history snapshots; business-scoped composite foreign
  keys prevent a visit linking to another business's customer or service.
- service_field_definitions, service_visit_field_values: additive optional
  provider-owned service definitions and immutable per-visit snapshots. Composite
  foreign keys bind each snapshot to the same service as its visit and definition.
  Existing category field definitions and snapshot rows remain unchanged.
- reminder_preferences, visit_due_overrides: lead days and preferred weekdays;
  effective schedule algorithm and consent enforcement follow later milestones.
- work_intervals, holidays, bookings, booking_events: time/date types, valid status
  and time bounds, business-scoped relationships, indexes; real scheduling,
  capacity and concurrency constraints are Stage 38.
- notifications: recipient/source unique constraint for deduplication,
  timestamps and read state.

All foreign keys restrict deletion. Times are UTC instants where applicable;
visit dates and working times are calendar/local values. JSON options use jsonb.
No real account, production data or secret is seeded. The initial Up migration
only adds schema, tables, constraints and indexes. Down is generated for
development rollback but must not be executed against existing data without
owner approval.

## Local verification only

Provide a disposable PostgreSQL instance; set ConnectionStrings__PerTime
privately (no connection string in source). Use Development mode and run
the explicit local migration commands:

```sh
dotnet restore --locked-mode
dotnet build --no-restore
ASPNETCORE_ENVIRONMENT=Development dotnet run --no-build --project apps/backend/src/Hosts/PerTime.Api -- --migrate-identity
ASPNETCORE_ENVIRONMENT=Development dotnet run --no-build --project apps/backend/src/Hosts/PerTime.Api -- --migrate-operations
```

For tests, set PERTIME_OPERATIONS_TEST_CONNECTION to a loopback disposable
database named `pertime_test_*` and run:

```sh
dotnet run --no-build --project apps/backend/tests/PerTime.Operations.Checks
```

The check applies migrations idempotently and validates duplicate mobile,
consent state, cross-business foreign keys, interval/work-hour constraints and
notification-source uniqueness using synthetic records. Never run this fixture
against an existing operational database. Production migration and access
policies require separate authorization.

Stage 33A adds the `account_sessions` table and migrates Stage 32 mobile values
losslessly from national 09... to the already-defined Identity E.164 format.
Session tokens are generated randomly, stored only as digests, role-bound,
time-limited by an explicit caller policy and revocable. The tested session store
is not by itself a production authentication deployment. Do not execute OTP
activation or deliver external SMS while the identity policy approval is pending.

Stage 34A uses the unique canonical-mobile index for transactional customer
registration after OTP verification. Insertions are idempotent under concurrency;
existing account identifiers and display names are preserved. Only the customer
role can be self-registered. Business relationships are not granted implicitly.

Stage 35A adds a reusable application-level tenant scope. Provider operations
require the session provider role and the business owner account ID; customer
operations require an active granted relationship bound to the exact canonical
account. Pending, revoked, mismatched and unassigned relationships are excluded
at SQL query time. This is not a database row-level-security policy; later
operations writes must authorize under the same predicates and enforce
concurrency in a transaction.

Stage 38A adds `BookingCapacity` to the business table (default 1, bounded
1–100). The migration preserves existing records and prohibits automatic
destructive downgrade. The booking engine locks the global customer account
then business and checks matching granted relationship, approved schedule,
active service and peak active-booking overlap before writing. All lifecycle
changes append an event in the same transaction. Capacity changes acquire the
business lock and cannot strand existing future bookings.

Stage 34E/39C adds a separate `membership_invitations` table for short-lived
business-issued QR invitations. Tokens are cryptographically random and only
their digest is persisted. Issuance and redemption serialize on the business,
with tenant-qualified relationships, expiry, revocation and single consumption.
Redemption uses the authenticated customer's verified identity and creates or
recovers a pending consent request; it never grants membership or access to
history. The customer must explicitly decide using the existing consent path.
Existing check-in QR tokens and validation remain independent. Apply this
additive migration only to an authorized database; backup/restore includes
the invitation table.
