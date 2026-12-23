# Durable SMS delivery and wallet settlement (Stage 42B)

The Kavenegar transport exists but **is disabled by default** in all release
configurations and tests. The approved provider key is not stored in Git or
printed. Use external secret configuration only, and keep the provider request
URI out of logs and exported traces.

- Customer explicitly opts into SMS for a granted business relationship; existing
  and newly created preferences default to false. Disabling reminders clears
  external SMS opt-in. The sender also revalidates canonical account/consent,
  current latest visit, effective due date, enabled preference and configured
  lead window before claiming. The claim is the transactional delivery
  authorization point; an already in-flight request cannot be recalled.
- Configure an approved cutover UTC, so old in-app reminders are not retroactively
  sent after activation. For the approved single-message tariff (one charge in
  rial), conservatively reject content longer than 70 UTF-16 code units or
  surrogate characters; multipart charging requires a separate approved policy.
- Each notification has a unique durable SMS claim and unique numeric provider
  local ID. Lock the account, business and granted relationship; reserve available
  wallet funds before calling the external API, never overdraw. Database state
  commits before the HTTP request. Provider acceptance and positive message ID
  settle one debit in a single transaction, using the claim ID for idempotency.
  Existing wallet credit rules still require a verified payment receipt only.
- Any unknown or crashed attempt retains the reservation. No blind resend, no
  manual wallet credit or manual release. The provider/admin wallet shows total,
  available, reserved and the latest delivery state/IDs, but never mobile or
  message contents. Acceptance is not handset delivery. Provider-verified
  reconciliation using the official local-ID status facility must be configured
  and tested before real activation; until then uncertain holds are not released
  or guessed. One Kavenegar account should be dedicated to this database; do not
  reuse a credential across unrelated databases that generate local IDs.

Live activation needs separate owner approval, verified Kavenegar sender/template
and secure key, approved actual per-message tariff (configured by an authenticated administrator in the SMS wallet panel), cutover and polling interval,
and reconciliation procedure. Explicit configuration names:
`Kavenegar__ReminderEnabled`, `Kavenegar__ApiKey`, `Kavenegar__Sender`,
`Kavenegar__ReminderCutoverUtc`,
`Kavenegar__ReminderPollSeconds`. The real OTP flag remains separate and requires
`Identity__OtpKey` and `Kavenegar__OtpTemplate`. No keys are committed and no
actual delivery or charge was executed. Provider SDK:
https://github.com/kavenegar/kavenegar-dotnet and
https://github.com/kavenegar/kavenegar-php/blob/master/src/KavenegarApi.php.


Stage 42C: No price is seeded or read from environment configuration.
Administrators create an append-only positive integer rial revision; providers
can read the current price. An unconfigured tariff prevents a claim even if the
worker is enabled. Each new claim snapshots its revision and exact charge under
the business lock. Price changes never alter an existing hold or ledger entry;
historical claims retain their prior exact amount. Configure a real approved
tariff before separately authorizing and enabling paid send operations.

## Stage 42D — Provider local-ID reconciliation

The independently disabled status worker uses the official Kavenegar
`sms/statuslocalmessageid.json` endpoint with the original numeric local ID.
See the provider's [REST documentation](https://kavenegar.com/rest.html)
(StatusLocalMessageId and the message-status table). Its lookup is limited to
the previous 12 hours; an invalid/unknown identifier (status 100) does not
prove that no charge or delivery occurred.

- Only outstanding sending/unknown claims at least two minutes old and inside
  the approved UTC cutover and 12-hour window are eligible. A persisted
  atomic check claim throttles duplicate queries across processes; at most
  100 candidates per pass. The worker performs status lookup only, never send.
- A response must match the exact local ID. Only a positive provider message
  ID and status 4 or 5 (forwarded to telecom), or 10 (delivered), can settle the
  original immutable, already reserved tariff via the existing idempotent wallet
  transaction. Queue, failed, canceled, unknown, undelivered, expired, malformed
  or transport-error responses never automatically debit, release or resend.
  Outstanding holds outside the lookup window require operator investigation
  and separate approved policy; there is no manual release or credit endpoint.
- Scoped wallet view shows the latest check time and recognized status,
  without message text, phone or secret. No handset delivery claim is made
  from an ordinary send acceptance.
- The separate flag `Kavenegar__ReconciliationEnabled=true` requires explicit
  authorization, secure `Kavenegar__ApiKey`, the same
  `Kavenegar__ReminderCutoverUtc`, and `Kavenegar__ReconciliationPollSeconds`
  (60–1800); it can be enabled for reconciliation while sending remains off.
  Before activation, verify a dedicated Kavenegar account/ID namespace,
  sender/template, tariff/billing and provider-side automatic resend setting
  disabled, and test actual account behavior with separate authorization.
  Never reuse credentials across unrelated databases or restore a stale
  database to an active sender. No real query, send, credit or charge
  is part of development verification.


### Login OTP (four digits)

The login adapter sends one HTTPS VerifyLookup request with the Iranian
national recipient, ASCII four-digit token (leading zeros preserved),
approved template name and `type=sms` as form fields, matching the
[official Kavenegar VerifyLookup example](https://github.com/kavenegar/kavenegar-examples-python/blob/master/verify_lookup.py).
OTP does not require the reminder sender line. Configure the approved
four-digit-capable OTP template in the Kavenegar account before enabling.
Use the protected PostgreSQL connection configuration, a rotated
`Kavenegar__ApiKey`, an independent random Base64 `Identity__OtpKey`
(at least 32 bytes), `Kavenegar__OtpTemplate`, and only on an authorized
deployment set `Kavenegar__OtpEnabled=true`. These settings are excluded
from test and local SQLite acceptance profiles. Do not copy secret values
into source or logs. Keep destination attempt ceilings, resend cooldown,
source limits and the five-minute lifetime; shorter OTPs have less entropy.
Provider transport acceptance does not prove handset delivery. Live
provider configuration and authorized paid delivery testing remain release gates.
