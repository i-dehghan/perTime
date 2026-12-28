# PerTime Laravel public business profile and directional membership

Contract aligned with the .NET Stage 62 implementation. Public discovery means
visible to an authenticated customer in the catalog, not anonymous access or
blanket sharing of an owner's profile. Both roles have independently authorized
sessions. No real SMS or third-party calls are made to request membership.

## Routes

| Method | Path (after `/api/v1/operations`) | Behavior |
| --- | --- | --- |
| GET | `/customer/explore` | Existing member-first cursor directory, with caller-only `membershipState` and `direction`. |
| GET | `/customer/explore/{businessId}` | Safe profile of a listed, active business or existing granted membership. 404 for undiscoverable or foreign closed/unlisted resources. |
| POST | `/customer/relationships/request` | `{businessId}`; verified current customer requests affiliation and consents, still pending. |
| GET | `/customer/relationships` | Caller's own status and direction. |
| POST | `/provider/businesses/{businessId}/relationships/{id}/decision` | Scoped owner may approve (`granted`) or reject (`rejected`) a customer-origin pending request. |

Discovery profile explicitly returns only `id`, `name`, `city`, `categoryId`,
`categoryName`, `mainCategoryId`, `mainCategoryName`, `isMember`, `isSaved`,
`hasPhoto`, `isMuted`, `membershipState` and `direction`. Nonmember photo
flag is false. Public service catalog is not exposed: the reference has not
explicitly authorized it, and its customer service query is membership-scoped.
No address, coordinates, contact details, owner/customer IDs, visit history,
preferences, actual booking data, or cross-tenant membership is disclosed.
The existing member endpoints are separately protected by the granted relation.

## Consent state rules

- `direction=provider`: an owner invitation or QR redemption is pending until
  the bound customer explicitly approves/rejects. Previous legacy rows keep
  their state, IDs and consent events; direction is defaulted to provider.
- `direction=customer`: the verified caller's account is bound to the pending
  row; only a scoped business owner, not the same user, may approve/reject.
  Pending binding is **not** membership, and all private data routes require
  `state=granted`. Customer cannot approve their own request.
- Original unique business/mobile row is reused on pending replays, including
  simultaneous opposite-direction requests, without flipping direction or
  duplicate notifications/events. Granted, rejected and revoked requests are
  not reopened. Existing granted membership retains customer revocation.
- Durable consent event and notification are committed with the mutation;
  the existing account/role content-free WebSocket revision advances in the
  same transaction and causes authorized scoped refetch, without exposing
  account, profile, relationship or notification data to sockets.
- Business locks serialize original invitation/QR, self-request, provider
  decision and protected scheduling operations. Invalid or foreign actor
  requests fail closed. No auto-grant, no role escalation, no direct messaging.

## Verification

Native PHP 8.4.29 full suite 35 tests / 840 assertions (128 new direction and
privacy assertions); native PostgreSQL 17.12 ten actual concurrency scenarios,
including four simultaneous duplicates -> one row/event, approve vs reject ->
one terminal decision, and opposite-direction invitation/request -> one pending
row. Representative prior SQLite data preserved 14 businesses, 56 relationships
(41 granted, 13 pending, one rejected, one revoked), 44 consent events, 42
bookings, 84 visits; prior PostgreSQL populated digests preserved and direction
non-null default checked. Reapplying both migrations did nothing; SQLite
foreign-key check clean. React 29 tests, real Chromium 320/400px and actual
native socket: nonmember clicks card, public profile, explicit consent click,
owner pending masked phone, approval live refetch, newly granted booking access,
member-first card and revocation immediately denies protected access. No external
traffic or page JS errors.

Browser route `/customer/businesses/:businessId` uses a dedicated public profile
and typed use case. Existing `/customer/details?business=...` remains the
member-only history/preferences workflow. The new profile does not make private
API requests for nonmembers. Local verification uses synthetic accounts only;
actual production deployment, external providers and physical-device acceptance
remain governed by the existing release gates.
