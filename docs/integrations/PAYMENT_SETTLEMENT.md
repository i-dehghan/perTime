# Verified payment settlement foundation (Stage 43A)

No payment service has been selected or enabled. The provider-neutral core is
implemented and tested against a synthetic verifier; it cannot initiate an
external charge or mark a browser redirect as a paid receipt.

- Business owner's intent has unique business/request ID, server-selected gateway,
  purpose, immutable price in rial, and purchased subscription plan/duration
  snapshot; wallet amount must originate from an approved package/config, not
  untrusted origin. A trusted future provider initiation binds a unique authority.
- Server-to-server verifier must return exact stored gateway, authority and amount,
  normalized IRR currency, and unique verified reference. Null, mismatches and
  unconfirmed responses cannot credit or grant time. Original intent remains
  available for retry of verification, never initiating another charge.
- Settle under the business lock and single PostgreSQL transaction. Wallet
  settlement inserts a verified receipt plus exactly one append-only credit.
  Subscription settlement records exactly one purchased entitlement with the
  original plan snapshot and extensions after any current entitlement, without
  crediting the SMS wallet. The purchaser is recorded as initiating actor,
  with explicit verified intent reference (not an admin manual entitlement).
- Provider/admin read-only scoped payment history excludes the external
  authority and raw gateway data. Wallet and subscription UI reflect actual
  stored records. There is no live payment mutation or manual credit endpoint.

Next, owner must select the gateway and approve merchant integration/configuration
and price packages; implement the specific initiation/verification adapter with
signed/validated callback correlation and test using the provider sandbox/fake
transport. Live payment activation, merchant credentials and charges remain
separately approved. Never pass customer data or secrets to logs or source.

## Stage 43B — Explicitly requested test gateway

Per owner decision (2026-12-21), use a first-party isolated test gateway until the
actual merchant information is available. The provider can enter a positive
integer rial test-wallet amount, or choose an active admin-defined subscription
plan, then opens the separate `/provider/payment-checkout/:intentId` screen.
It offers **تأیید پرداخت** and **انصراف / پرداخت ناموفق**; no bank card or
actual money is involved. Both decisions return to the originating panel with
the server-stored result, never trusting a browser return query as payment proof.

- Explicit startup configuration: `ASPNETCORE_ENVIRONMENT=Staging`
  (or Development), `Payments__SandboxEnabled=true`, and an **isolated loopback**
  PostgreSQL database named `pertime_sandbox_*` or `pertime_test_*` with
  both tracked migrations already applied. External Kavenegar OTP, reminders,
  and reconciliation must all be disabled. Never use actual customer records.
  The authenticated provider/ownership checks and HTTPS write-header contract
  still apply; there is no public test login, admin credit or authentication bypass.
- Production refuses the flag at startup, does not map checkout/decision APIs,
  and refuses readiness if connected to a database with synthetic gateway rows.
  A sandbox-funded wallet cannot fund actual SMS. Keep the synthetic database
  separate from production and never restore it into production. Feature flags
  are explicitly off in the release container and Compose.
- Initiation uses the existing immutable payment-intent and authority binding.
  Sandbox provider state/reference are persisted in a separate table; first
  terminal decision wins. Failed/cancelled intent has a failure time and no
  wallet credit or entitlement. Successful decision is verified server-side by
  the sandbox verifier and uses the existing exact IRR, amount, gateway,
  authority, reference checks and atomic idempotent wallet/subscription
  settlement. Retry after a lost response does not produce a second debit,
  payment or entitlement. The synthetic reference is marked as such in history.
- Actual CI browser execution starts the compiled production binary with the
  sandbox off, verifies normal panel tests, makes a fresh synthetic DB copy,
  then starts the same binary in Staging with the flag enabled and exercises
  wallet success/failure, paid subscription, role/ownership/header denial,
  idempotence and return. No live processor, API key, charge, real payment or
  external callback is used.
