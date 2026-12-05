# Project state

Phase 0 is in progress on `feature/phase-zero-integration`, based on
`ecf5ceb7271e5b4c065e84f52d43d7120b93dca5` on the same local branch.
The user confirmed the existing public `i-dehghan/perTime` repository as
`origin`. Fetch succeeded and no remote branches were present. The GitHub CLI
is unauthenticated.

- Backend: .NET SDK 10.0.115 restore from local cache and build succeeded with
  zero warnings and errors. NuGet vulnerability audit requires network access.
- Integration: the CI script starts a uniquely named PostgreSQL 17.12
  environment and binds both services to ephemeral loopback ports. Local
  execution passed all HTTP smoke assertions with PostgreSQL available and
  after stopping it. The temporary container, network and volume were removed.
- Web: Angular 21.2.26 production PWA build passed. The loopback preview served
  the page, manifest, icons and worker configuration with HTTP 200. The browser
  rendered the shell and requested the worker and prefetch assets. Offline
  reload and installation were not explicitly tested.
- Combined preview: Angular and the versioned status endpoint run from the
  API host at port 5080 with a temporary PostgreSQL database. The browser
  displayed readiness and completed a manual retry. API and Angular builds
  succeeded. Integration tests assert both readiness states and no-store.
- Mobile: native development and CI are paused at the user's direction.
  Angular PWA is the active client delivery path.
- Figma: read-only metadata verified for the style guide, UI, components and icons.
  The supplied initial page has no frames. Visual comparison is pending.
- CI: GitHub Actions definition is local and has not run.
- Database migrations: none. MVP data model and module boundaries are documented
  as future implementation work.

- Identity MVP began with Iranian mobile syntax validation and canonicalization,
  a documented versioned endpoint and OTP domain rules. The owner approved the
  OTP and session policy recorded in ADR 0002. No schema migration was added.
  The full build, identity checks and PostgreSQL integration suite passed.
  The preview from the previous slice uses the earlier host process.

Next: persist OTP challenges with cross-instance atomic verification and
limits, wire the development delivery adapter and issue the secure PWA session.
Publishing to GitHub remains pending local authentication.
