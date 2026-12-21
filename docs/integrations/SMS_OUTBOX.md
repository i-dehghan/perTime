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
