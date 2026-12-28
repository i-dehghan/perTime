# Customer business discovery
The customer-only `GET /api/v1/operations/customer/explore` (PostgreSQL) and
`GET /api/v1/workspace/customer/explore` (local SQLite) endpoints expose a
paginated discovery projection, distinct from the existing member-only
`/customer/businesses` resource used by booking, customer history, photos,
reminders and QR. They return only business ID, name, city, category (and
root category where available), membership flag and membership-scoped
saved/photo/mute flags plus the authenticated customer’s own membership state and request direction (nullable). Nonmembers never receive a private photo, street
address, coordinates, contact data, customer relationship or visit details.
A PostgreSQL nonmember business is eligible when its category and parent
category are active and its owner currently has a provider role; SQLite
requires a registered category. Existing granted members remain visible even
if registration is incomplete. No visibility toggle is invented.

The response is `{ items, hasMore, categories }`; page size defaults to 12
(range 1–50). Order is granted-member group first, then business ID within
each group. For the next page, send the final returned item's `id` and
`isMember` as `afterId` and `afterMember`. Both cursor fields are required
together. Optional `query` (maximum 120 characters), `category` (root
category), and `savedOnly` (only member-scoped saved businesses in PostgreSQL)
are applied server-side. Search normalizes Arabic/Persian yeh and kaf, ZWNJ
and case. The client resets pagination on filter changes, rejects stale
responses, deduplicates rows if membership changes during paging, and offers
a manual continuation button alongside automatic infinite scroll.

Nonmember cards open `/#/customer/business-profile?business=<id>`, which calls
`GET /api/v1/operations/customer/explore/{businessId}` (or
`/api/v1/workspace/customer/explore/{businessId}`). The profile returns the
same projection and registration scope as a discovery item, with 404 for an
ineligible or unknown ID. It deliberately publishes no additional catalog,
contact, image, precise location, history, booking or preferences for nonmembers.

Customer-origin membership is requested with an explicit consent confirmation on
that page; authenticated `POST /api/v1/operations/customer/relationships/request`
(or `/api/v1/workspace/customer/relationships/request`) takes
`{ "businessId": <id> }` and returns the pending relationship ID. Customer and
business IDs cannot be substituted to join another customer. The authenticated
owner approves/rejects at `POST /api/v1/operations/provider/businesses/{businessId}/relationships/{id}/decision`
(or `/api/v1/workspace/businesses/{businessId}/relationships/{id}/decision`) with
`{ "state": "granted" | "rejected" }`. Customer-origin pending requests
are not customer-approvable; owner-issued invitations and QR retain the existing
customer decision process. Both directions use one unique relationship per
business/mobile (request replay returns the same pending row) and never silently
reopen a rejected or revoked request. Self-join via a provider’s own customer
session is rejected. Pending never grants access; only an owner approval after the
customer's explicit request activates the member scope. A customer retains the
existing ability to revoke active consent. Notices are persisted in the same
transaction and visible in the correct role inbox. After commit, the existing
authenticated role/account socket emits a content-free `membership.changed`
invalidation for both parties so the profile, Explore, relationship list and
notification inbox reload automatically. Replays produce no duplicate event.
No SMS, push or external delivery is made.

The consent-scoped member business list in both SQLite and PostgreSQL includes
nullable `latitude` and `longitude` from the saved profile. The public Explore
projection deliberately does not include them. Pending, rejected and revoked
relationships cannot retrieve the member record or its point.
