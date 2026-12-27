# Customer business discovery
The customer-only `GET /api/v1/operations/customer/explore` (PostgreSQL) and
`GET /api/v1/workspace/customer/explore` (local SQLite) endpoints expose a
paginated discovery projection, distinct from the existing member-only
`/customer/businesses` resource used by booking, customer history, photos,
reminders and QR. They return only business ID, name, city, category (and
root category where available), membership flag and membership-scoped
saved/photo/mute flags. Nonmembers never receive a private photo, street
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

Nonmember cards are discovery summaries, not invitations or new consent.
The existing business-request/customer-approval process is unchanged.

The consent-scoped member business list in both SQLite and PostgreSQL includes
nullable `latitude` and `longitude` from the saved profile. The public Explore
projection deliberately does not include them. Pending, rejected and revoked
relationships cannot retrieve the member record or its point.
