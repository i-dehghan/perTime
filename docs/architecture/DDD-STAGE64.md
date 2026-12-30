# Stage 64 — capacity, relationship QR and notification lifecycle
Base: `d9ad1af1f3cf8fe9c121c3dba54b89aa11bce858` on feature/phase-zero-integration.

## Domain and application ownership
* Bookings: CapacityWatch constructs a scoped future interval, retires expired
  Tehran appointments or lost relationships, supports idempotent stop and
  one-shot fulfilment. The adapter checks offer, mute, schedule and actual
  availability with the existing ordered account/business/relationship locks;
  the alert does not book or hold a slot. The notice and fulfilment commit
  atomically. A slot expiring during the final availability check is retired
  without an alert.
* Relationships: the two purpose-specific QR code value policies share the
  same 32-byte cryptographic randomness, SHA-256 digest and 120-second expiry.
  Separate check-in and invitation aggregate factories ensure only valid
  digests and scoped identities are persisted. RelationshipQrUseCases rejects
  malformed or wrong-purpose input before calling the respective port. The
  application never grants consent or assumes a scanned token exists. The
  existing locked SQL CAS remains authoritative for rotation, expiry, ownership,
  consent, and one-time consumption. The isolated SQLite check-in uses the same
  code policy; it retains its separate schema and identifiers.
* Notifications: Notification.Raise creates a durable recipient/source identity
  for capacity, booking and relationship events in the existing transactions.
  NotificationInboxUseCases validates page limits (1–10,000, size 1–100)
  independently of HTTP. Scoped visibility and first-read SQL CAS remain
  authoritative; stored read time is not overwritten. The bulk deduplication
  SQL for scheduled reminders stays in infrastructure.

No migration, dependency upgrade, public API shape, QR prefix, rate limit,
consent policy or provider integration change. Do not equate aggregate ownership
with separate deployable hosts. The monolith's single transaction remains the
boundary per ADR 0006. No real SMS, OS push or payment was sent.

## Parity
Laravel/React at `6868ab4df7503aa5cf16e7766c14dcf95a6070ba` already implements
the same scope-specific QR purposes with two-minute expiry, separate explicit
consent and atomic single-use, capacity watch opt-in/mute/availability/one-shot
generation, and role-scoped inbox. Their existing implementations and tests
are the behavioral comparator; the .NET assembly refactor does not require
a corresponding API or UI change to Laravel.
