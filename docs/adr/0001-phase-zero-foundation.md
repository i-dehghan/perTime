# ADR 0001 — Phase 0 foundation

Status: Baseline requested for Phase 0. Domain designs remain proposed.

Use a monorepo with one ASP.NET Core deployment, a standalone Angular admin
workspace, and separate Flutter products sharing code. Keep domain boundaries
inside the monolith. Introduce persistence and messaging abstractions with the
features that consume them. Expose versioned contracts and use PostgreSQL as the
development database. Use database readiness and independent process liveness.

Current client direction: Angular PWA is active and native Flutter development
is paused by the project owner.
