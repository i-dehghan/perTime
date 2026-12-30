# PerTime release 1.0 go/no-go checklist — 2026-12-21

**Technical package:** 1.0.0-beta.29; branch `feature/phase-zero-integration`.
An independently validated candidate is available, not an official published
production version. Version control is the authoritative implementation; CI
status and checksums must be verified for the exact candidate commit.

| Area | Current status | Evidence / remaining |
|---|---|---|
| Customer/provider/admin, RTL and Jalali | Implemented and exercised | Real PostgreSQL, Chromium role flows, dashboards, onboarding, history, booking, support, consent, separate QR membership invitations and check-in, catalog and administration. |
| Recurring due/reminders/capacity/schedule | Implemented and exercised | Actual PostgreSQL integrity, concurrency, 125-obligation worker paging, one-shot capacity alerts. Booking offers business-configured whole slots via selectable buttons. |
| Verified-only wallet and payment core | Implemented and exercised | Fake verifier tests exact currency/amount/authority, atomic wallet/paid-subscription settlement and idempotency. Owner-approved isolated test gateway success/failure and verified wallet/subscription settlement implemented; actual merchant gateway selection, credentials and provider-specific callback/verification still required. |
| Kavenegar SMS | Transport and gated outbox implemented | Exact opt-in, reserve before dispatch, hold ambiguous outcome, acknowledged debit once. Administrator-configured audited tariff implemented; real sender/template, approved single-message tariff, cutover, positive local-ID reconciliation is implemented and fake-tested; verified account-specific billing and authorized live query/delivery test missing. No real SMS or charge. |
| Central financial and SMS reports | Implemented | Verified deposits and subscription receipts grouped by gateway, exact posted SMS debits, current reservations and bounded attempts; no inferred carrier expense or profit. Actual merchant/operator reconciliation remains a release gate. |
| Authentication/administrator | Secure server-side OTP, role isolation and operator bootstrap implemented | Owner requested four-digit OTP on 2026-12-24; cryptographic server generation and existing security limits remain. Actual OTP provider config and initial administrator explicitly authorized provisioning still required; no admin self-registration. Isolated local Staging acceptance supports server-generated test OTP with in-memory autofill and explicit verification, unique synthetic accounts and configured administrator password; none available in Production. |
| Design | Focused Figma alignment completed | Core dashboards use exact ring assets, member-first customer exploration uses bounded pages and consent-scoped member actions; directory and working-hour cards use approved Figma references and original icons, owner-provided covers use server-normalized scoped images; owner-approved self-hosted Vazirmatn; complete all-frame visual review remains. No direct customer-business chat as requested. |
| Security | Production package isolates local SQLite, verified secret scan, no private API cache | Local-only SQLite upgrade optional/pending; production-specific security acceptance and credential rotation/storage required. No real-data testing. |
| PWA | Installed shell/worker behavior tested with Chromium | Native Android/iOS device installation and camera, actual device acceptance not executed. See [physical-device acceptance checklist](DEVICE_ACCEPTANCE_FA.md). Flutter paused by request. |
| Infrastructure and recovery | Docker/CI and actual backup/restore proven with synthetic data | Release stack loopback-only by default; production TLS, server, secrets, database/storage encryption, monitoring destination, retention, RPO/RTO and restore plan must be approved and configured. |
| Release | Beta archive generated from compiled production binary | Exact CI artifact/version/checksum and test status required. No production publishing, main merge, external charge or deployment authorized. |

## Explicit remaining requirements before official 1.0 release

1. Owner selects the merchant gateway and approves its integration, expected plan
   and wallet package prices, merchant identifiers and secret configuration.
2. Owner supplies/approves Kavenegar sender, OTP template, single-message tariff,
   cutover, polling, dedicated provider account, disabled provider-side automatic resend and verified reconciliation policy. The previously provided API key is
   not stored in Git; use a rotated credential from approved secret storage. Obtain
   separate explicit permission before actual paid SMS or payment tests.
3. Owner confirms target production environment, HTTPS/domain/certificate,
   protected PostgreSQL credentials, external monitoring+backup policy, and
   the existing OTP-verified account for first administrator provisioning.
4. Sign off on remaining Figma frames and target physical-device
   tests; agree real traffic/load targets and security review. Re-run the exact
   candidate's CI, migrations on authorized staging data, restore drill and
   acceptance, then obtain explicit publication approval.

Never bump the version to 1.0.0, merge to main, deploy production or claim that
real external payments/messages work until the relevant gates are satisfied.
