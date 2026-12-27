# ADR 0003 — Isolated acceptance authentication

Status: product-owner direction on 2026-12-21. The owner requested
server-generated code autofill before the SMS provider is available, a
username/password administrator, unique mobile accounts, and seeded businesses.
This is explicitly limited to the local acceptance environment and does not
replace ADR 0002 in Production.

- A separate, opt-in `Identity:SandboxEnabled` is permitted only in
  Development/Staging with dedicated loopback PostgreSQL database name
  `pertime_sandbox_*`. It requires the normal OTP digest key, rejects legacy
  workspace mode and external SMS/reconciliation switches, and requires actual
  loopback HTTPS client and host for test authentication endpoints.
- The regular challenge is issued and stored using the existing secure OTP
  engine, with four digits, five-minute expiry, attempt limit, cooldown and
  atomic consumption. Only the isolated response contains the generated code
  for in-memory autofill. The visitor still cannot proceed without verification.
  Verification creates or retrieves the canonical unique account and assigns
  only the requested customer/provider self-service role. Existing account
  names, relationships and business ownership are not replaced.
- An optional configured test administrator username/password is bound to an
  existing verified-role administrator identity. It issues the ordinary
  revocable secure cookie, observes write header/origin, uses rate limiting
  and never self-registers admin. The owner-chosen credential is external,
  never a repository default password or production secret.
- The seeded fictional dataset requires explicit invocation and has persisted
  administrator-audit marker; repeat seeding preserves previous changes. No
  SMS, ledger credits, real payment or actual customer information is seeded.
  Production readiness rejects dedicated sandbox database names and the seed
  marker, regardless of enabled flags. Production refuses sandbox activation.
- The UI requests capabilities before showing test-only behavior; production
  OTP delivery and explicit registration remain unchanged. No browser storage
  or URL contains the verification code or password. The portal routes directly
  to the sign-in form rather than requiring clicking through a splash screen.

Retire the acceptance switches and synthetic database from a live deployment.

## Superseding decision (2026-12-26)

Customer/provider OTP is entered manually. The default local SQLite profile requires real Kavenegar SMS configuration; test code disclosure is restricted to explicit isolated fixtures. The Angular client never retains or autofills a returned code.

## Superseding decision (2026-12-27)

Until live SMS is operational, the owner requested no Kavenegar calls and automatic four-digit OTP prefill in the .NET local acceptance profiles. Both Debug Development launch profiles explicitly enable fixture OTP and disable live OTP. The configured private SMS file is skipped. Angular only consumes the exact server-generated code if the prior access-mode response explicitly authorizes isolated authentication; the code stays in memory, and the user must confirm against the backend. Resend uses the new challenge, and live/Production mode still never discloses or autofills an OTP. Existing password admin, role-bound sessions, expiry, attempt limit, single use and production rate limiting are unchanged.
