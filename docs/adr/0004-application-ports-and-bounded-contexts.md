# ADR 0004 — Application ports and bounded-context dependency direction

- **Status:** Accepted for the .NET/Angular integration branch (stage 58)
- **Decision:** Complete the application-boundary refactor within the existing modular monolith; do not introduce new separately deployed backend services.
- **Context:** Stage 57 grouped entities and handlers into contexts but several HTTP endpoints and UI components still coupled business flows to concrete adapters. Three panel builds and the existing SQLite acceptance workflow must remain compatible.

## Decision

1. A context owns its domain rules and typed application inputs, outputs, commands and queries. Domain and application have no dependency on EF Core, SQL, HTTP, Angular or a network adapter. Application contracts identify their caller from validated scope, not untrusted input. Infrastructure implements those contracts; the composition root wires implementations.
2. Define ports at a useful use-case or query boundary rather than a generic CRUD repository. Transactional adapters may execute lock-sensitive persistence atomically (e.g. booking capacity, consent, wallet, outbox); do not split a required transaction across requests or database services. Pure domain policies, such as booking status transitions, are shared across persistence adapters.
3. An HTTP endpoint handles authentication, validation of transport requirements, DTO mapping and status codes. For a committed booking, the application command may publish an ephemeral invalidation only **after** the transactional adapter reports a committed change. Idempotent repeats do not produce new events. The durable event and notification are stored atomically with the write.
4. Frontend UI handles layout, forms, interaction and lifecycle; application coordinates user intentions and read/write orchestration through typed ports; infrastructure holds HTTP paths, payload adaptation and role-aware transport. The server remains the source of truth for access, capacity and persistence.
5. The local SQLite acceptance adapter is intentionally isolated, uses different persisted identifier types and is not included in production artifacts. Do not mix local identities, storage or routes with PostgreSQL. Local behavior remains supported through its own typed contracts where extracted. Flutter and the separate Laravel/React branch remain out of scope.

## Dependency map

```mermaid
flowchart LR
    HTTP[ASP.NET HTTP endpoints] --> APP[Application contracts and use cases]
    APP --> DOM[Domain rules and models]
    PG[PostgreSQL transactional adapters] --> APP
    PG --> DB[(PostgreSQL)]
    SQ[Isolated local SQLite adapter] --> APP
    SQ --> LDB[(Local SQLite)]
    ROOT[Composition root] -. wires .-> PG
    ROOT -. wires .-> SQ
    UI[Angular UI: customer / provider / admin] --> WEBAPP[Frontend application ports and workflows]
    WEBAPP --> WEBDOM[Frontend domain models]
    WEBINF[Role-aware HTTP adapters] --> WEBAPP
    WEBINF --> HTTP
```

## Consequences

- Keep public route shapes and response semantics, existing role/tenant controls, EF entity identities and migrations, deployment artifacts and approved Figma layout unchanged. The refactor does not require a schema migration.
- The modular monolith avoids distribution overhead and cross-service transaction inconsistency while maintaining useful seams for future extraction. Moving a context to a service would require a separate architecture decision, operational infrastructure, a versioned external contract and transaction/event redesign.
- Prefer compile-time application contracts, dependency checks and behavioral regression against the real host and databases over folder-name assertions alone. An existing persistence adapter can retain atomic query/update details without pretending the application owns EF transactions.
- Remaining debug-only legacy acceptance code and unchanged UI presentation utilities should be documented honestly. This ADR does not certify full production readiness or live external message delivery.
