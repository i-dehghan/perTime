# Expanded local acceptance fixtures

The default Debug / Development SQLite acceptance host installs an additional
versioned synthetic dataset once per local database, after importing any
owner-supplied private local scenario. An existing installation does not
need a reset: pull the branch, restart the usual API, and sign in normally.

The fixtures are fictional Persian people and businesses, with validly
formatted Iranian mobiles for **local testing only**. They are not verified
real phone numbers, recipients, businesses or addresses. No SMS or payment
is sent; sign in using the isolated local Development profile, which prefills the four-digit backend code and requires confirmation. Never use these identifiers
against a live SMS provider or production database.

A clean database receives the additional 14 provider owners, 12 customers,
14 complete registered businesses across nine categories, 28 services,
42 already-granted overlapping synthetic memberships, 14 pending invitations
and 42 slot-aligned appointments. It also receives 84 visit records with
historical field snapshots where category definitions permit valid data.
If an existing category has an unknown required field, its synthetic visit
is skipped rather than bypassing that requirement. The original seed and
private local scenario remain intact. Discovery now spans more than one
normal 12-item page.

Example local sign-ins:

| Panel | Fictional mobile | Fictional name |
|---|---|---|
| Customer | 09000004001 | آرمان نوری |
| Customer | 09000004002 | ریحانه موسوی |
| Customer | 09000004009 | نیما فراهانی |
| Provider | 09000005001 | فرهاد باقری |
| Provider | 09000005003 | سعید رضوانی |
| Provider | 09000005009 | نازنین عابدی |

The customer range is 09000004001 through 09000004012; the provider range
is 09000005001 through 09000005014. The first provider owns «تعمیرگاه خودرو
پویش» and has existing synthetic members; customer 09000004009 has a pending
request from that business and may accept or reject it. Granted members have
their own visits and appointments. Unrelated customers may see only public
discovery metadata, not private records; ordinary application validation
and authorization still apply.

The import is transactional and marked only after success, with no updates
to existing accounts, business names, visits, bookings or consent. Existing
account numbers and numbers already referenced by a client or invitation
are skipped, including private fixture imports. As a result, a preexisting
collision can reduce fixture counts. Edits and revocations are preserved on
later restarts. The synthetic namespace is reserved for testing and should
not be used in a private local scenario. Administrators may disable new
fixture installation via `LocalAcceptance__ExpandedFixtures=false` before
first import; this is only an opt-out and never removes installed data.

The fixture class is excluded from compiled product releases and does not
alter the production PostgreSQL seed, authentication, payment or SMS paths.
