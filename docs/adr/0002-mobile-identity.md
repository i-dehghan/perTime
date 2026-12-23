# ADR 0002 — Mobile identity

Status: Revised and approved by product owner on 2026-12-24 (four-digit OTP).
This supersedes the previously approved six-digit length. The shorter code
has lower entropy; existing expiry, attempt lockout, resend and source rate
limits remain mandatory. In-flight six-digit challenges expire or must be
reissued; neither format is accepted simultaneously.
No actual SMS delivery is authorized by this decision.

The identity module parses Iranian national and international mobile syntax
into a canonical E.164 representation. Persian and Arabic-Indic digits map to
ASCII digits. The format endpoint accepts a POST body and returns HTTP 204
for valid syntax or HTTP 400 with a field error. It returns no phone number
and performs no account or carrier lookup.

The backend uses a four-digit cryptographically generated OTP, a
five-minute validity window, no more than five failed attempts within the active destination challenge window and a
60-second resend cooldown. Resending within an active challenge window preserves failed attempts; a locked destination cannot resend until expiry. Persist challenge state
and consume valid challenges atomically across API instances. Issue a host-only Secure, HttpOnly, SameSite=Strict cookie for the same-origin HTTPS PWA with an absolute 24-hour session lifetime. Only existing accounts with assigned roles may sign in. Require an explicit same-origin custom write header and no credentialed cross-origin access. Persist protected verification material and never log
codes. Use a test delivery adapter locally and connect a real SMS provider
only after its configuration is approved.

Reference: [Iran national numbering plan](https://www.itu.int/oth/T0202000066/en).

The PostgreSQL adapter uses a conditional upsert to enforce resend cooldown
across instances and a row-locking transaction to serialize verification.
It stores keyed digests and rotates a destination's current challenge on
resend. The login application service sends only a challenge that was
successfully stored and delegates delivery to an injected adapter. Integration
tests use an in-memory adapter and verify the delivered code against a separate
store instance. The HTTP request, verify, me and logout endpoints are now connected to PostgreSQL OTP/session storage. The production host registers Kavenegar IOtpDelivery only when explicitly enabled and configured; otherwise requests fail closed with HTTP 503. The OTP HMAC key is supplied via secret configuration (Identity__OtpKey, Base64 encoding of at least 32 random bytes), never source control. Source sliding-window limits are 10 requests/minute and 30 verification requests/minute per observed peer IP per instance; do not trust unconfigured forwarded headers. Shared ingress/distributed source limiting, trusted proxies, retention and production delivery are release prerequisites. The local workspace remains isolated. The production operations data APIs and account/consent lifecycle follow later stages.
