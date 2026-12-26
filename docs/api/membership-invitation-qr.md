# Business membership invitation QR

A verified provider selects an owned business on the relationships screen
and creates a single-use two-minute QR invitation. The QR has only the
opaque `pertime:invite:v1:` token; it carries no phone number, owner data or
customer identity. Creating a replacement invalidates the previous unused
invitation for that business. The server persists only a SHA-256 digest and
timestamps/audit references.

- PostgreSQL issue: `POST /api/v1/operations/provider/businesses/{businessId}/relationships/qr/issue`.
- PostgreSQL redeem: `POST /api/v1/operations/customer/relationships/qr/redeem` with `{code}`.
- SQLite local acceptance issue: `POST /api/v1/workspace/businesses/{businessId}/relationships/qr/issue`.
- SQLite local acceptance redeem: `POST /api/v1/workspace/customer/relationships/qr/redeem`.

Existing write headers, role checks and server-owned business validation apply.
Issuance returns `{code, expiresUtc}`. A customer signs in to their own
verified account, scans with the camera or manually enters the code in their
relationships screen, and explicitly submits it. The verified account supplies
their mobile; the client cannot choose another identity or business.
Redemption serializes against rotation and existing mobile requests and creates
only a pending request, or identifies an existing pending request. It returns
the request ID. It does **not** grant consent or access to private profile,
booking, photo, history or check-in functions. The customer uses the existing
consent confirmation UI to grant, reject or later revoke. Rejected, revoked,
or already granted relationships are not reopened by QR; expired, forged,
wrong-purpose, rotated or used codes fail. No live SMS is sent.

The QR camera scanner runs only on explicit action and stops on recognized
code, cancellation and navigation. Scanning alone does not submit. The
manual input works without camera permissions. Physical-device camera
acceptance remains a release gate; synthetic browser acceptance verifies
rendered QR, decoder round-trip, manual submission, consent and replay denial.

The PostgreSQL migration adds the `membership_invitations` table only; the
local SQLite startup creates an equivalent additive table. No existing records
or consent are migrated or overwritten. These are membership invitations;
the separate two-minute customer check-in QR format and workflow are unchanged.
