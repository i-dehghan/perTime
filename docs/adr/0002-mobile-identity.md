# ADR 0002 — Mobile identity

Status: Prior OTP policy approval withdrawn. The frontend follows the four-digit
Figma design. Revisiting backend OTP policy and wiring is deferred until the
frontend work is complete.

The identity module parses Iranian national and international mobile syntax
into a canonical E.164 representation. Persian and Arabic-Indic digits map to
ASCII digits. The format endpoint accepts a POST body and returns HTTP 204
for valid syntax or HTTP 400 with a field error. It returns no phone number
and performs no account or carrier lookup.

The existing backend prototype uses a six-digit cryptographically generated OTP, a
five-minute validity window, no more than five attempts per challenge and a
60-second resend cooldown. Apply additional limits by destination and source. Persist challenge state
and consume valid challenges atomically across API instances. Issue a secure
HttpOnly cookie for
the same-origin PWA. Persist protected verification material and never log
codes. Use a test delivery adapter locally and connect a real SMS provider
only after its configuration is approved.

Reference: [Iran national numbering plan](https://www.itu.int/oth/T0202000066/en).

The PostgreSQL adapter uses a conditional upsert to enforce resend cooldown
across instances and a row-locking transaction to serialize verification.
It stores keyed digests and rotates a destination's current challenge on
resend. The login application service sends only a challenge that was
successfully stored and delegates delivery to an injected adapter. Integration
tests use an in-memory adapter and verify the delivered code against a separate
store instance. HTTP login routes, source throttling, retention and cookie
issuance are follow-up application and infrastructure work.
