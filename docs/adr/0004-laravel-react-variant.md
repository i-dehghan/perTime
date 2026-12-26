# ADR 0004 — Laravel/React variant (accepted)

**Date:** 2026-12-26
**Scope:** `feature/laravel-react-integration`
**Origin:** product owner explicitly approved an independent stack variant for technical review.
**Reference implementation:** [beta.29, 7134b98](https://github.com/i-dehghan/perTime/tree/7134b98d3ba9ae5f2f39c81b71ca1e74306a990f).

## Context and decision

Team availability favors PHP and JavaScript. Keep the product's boundaries,
Persian design language, APIs and tenancy rules. Replace the active runtime
with Laravel 13 and PHP 8.4, React 19 and strict TypeScript. Retain the original
source solely for comparison; never merge this work into the .NET branch.

```mermaid
flowchart LR
  Browser["React PWA / three role portals"] --> API["Laravel v1 HTTP API"]
  API --> Identity["Identity + role sessions"]
  API --> Catalog["Catalog + admin"]
  API --> Consent["Membership + QR"]
  API --> Operations["Booking + visits"]
  API --> Commerce["Commercial + support"]
  Operations --> DB[("SQLite local / PostgreSQL")]
  Identity --> DB
  Catalog --> DB
  Consent --> DB
  Commerce --> DB
  Worker["Laravel scheduler"] --> DB
  Worker --> Notifications["Internal notifications"]
  Identity -. "opt-in VerifyLookup" .-> Kavenegar
```

- **Modular monolith.** Feature-specific controllers validate HTTP requests,
  services encapsulate business rules and transactional queries. Shared
  primitives are limited to identity, authorization, security and pagination.
  Migrations are ordered and additive. Laravel's container resolves dependencies;
  no service locator or generic repository is required.
- **Identity boundary.** OTP challenges store keyed digests, never plain codes;
  panel sessions store token hashes, with independent cookies and scopes.
  Each operation scopes by the authenticated actor and explicit consent. Same
  origin, CSRF header and strict cookies; the disposable test fixture is explicit and loopback-only; real and fixture OTP entry is manual.
  Real SMS requires separately configured Kavenegar and production secrets.
- **Concurrency boundary.** Scheduling and membership state transitions,
  QR consumption, wallet settlement and subscription renewals use transactions,
  row locks on PostgreSQL, state preconditions and unique keys. SQLite is the
  isolated local development store, not a production concurrency proof.
- **React architecture.** Feature routes split by role, shared API client,
  bounded server state through TanStack Query, typed request/response contracts,
  reusable design components. Keep the user-provided PDFs and Vazirmatn.
- **Background processing.** Internal reminder and capacity workers use
  durable database uniqueness and scheduled commands. No paid reminder delivery
  or live gateway without authorization. Fake payment gateway is local only,
  never a manually credited wallet and never reported as real funding.
- **Data ownership.** New database schema is independent; don't point PHP at the
  existing .NET database. A real migration/import is a distinct, audited
  operation, not an automatic destructive conversion.
- **Quality gates.** Locked Composer/npm dependencies, PHP feature tests and
  PostgreSQL integration, React type-check/build/tests and browser acceptance,
  secret scan. Review parity and security before release.

## Consequences

The team can evaluate the same domain in a PHP/TypeScript ecosystem without
risking the previous deliverable. The additional variant requires its own CI,
configuration, migration and visual-verification evidence. Production deployment
and product parity are not asserted merely by implementing these modules.
