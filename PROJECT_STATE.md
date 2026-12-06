# Project state

Phase 0 is in progress on `feature/phase-zero-integration`, based on
`741dae7230236ff8bd043fc26dda585c7c132281` on the same local branch.
The user confirmed the existing public `i-dehghan/perTime` repository as
`origin`. Fetch succeeded and no remote branches were present. The GitHub CLI
is unauthenticated.

- Backend: .NET SDK 10.0.115 restore from local cache and build succeeded with
  zero warnings and errors. The NuGet audit completed with the patched OpenAPI
  dependency and no warnings.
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
- Database migrations: `InitialOtpChallenges` adds the identity challenge
  table. It was applied twice to an isolated integration database to verify
  that a second migration run is safe.
  The explicit preview command applied it to the dedicated browser-preview database.

- Identity MVP began with Iranian mobile syntax validation and canonicalization,
  a documented versioned endpoint and OTP domain rules. The owner approved the
  OTP and session policy recorded in ADR 0002.
  The full build, identity checks and PostgreSQL integration suite passed.

- Identity persistence: PostgreSQL enforces a single current challenge per
  destination digest, resend cooldown, expiry and transactional attempt or
  consumption updates. PostgreSQL concurrency and API smoke tests passed. The
  API host does not yet expose OTP issuance or login.

- OTP requests and verification are connected to the PostgreSQL store through
  the application service. The integration harness validated delivery with an
  in-memory adapter and verified against a second store instance.
- Browser preview: Angular and Swagger run on loopback port 5082 and Adminer
  on 5083. All surfaces returned HTTP 200 and rendered in separate Codex
  browser tabs. The native Chrome connection was unavailable. Adminer opened
  at its login screen. Database readiness and the OTP table were verified.

- Frontend-first delivery: six Angular preview routes cover splash, sign-in
  and four-digit verification for Customer and Provider. Fifty-seven additional
  full-height frames and separate overlays remain. The admin design and Dana
  font have not been identified in usable form. The previous OTP approval was
  withdrawn. The backend prototype is not connected to the preview forms.
  On loopback, both verification previews generate and fill a four-digit
  demo code in browser memory and compare it locally on submission. The Figma
  two-minute timer runs locally and unlocks demo code regeneration.
- Local demo credentials supplied by the owner are reserved for later local
  account provisioning. No credential values are stored in the repository.

Next: continue the customer and provider screens from their Figma nodes.
Backend service work follows the frontend. Renewing the Figma session and
reading design context failed because the connector returned Unknown tool.
Automatic approval review returned HTTP 404 when attempting to refresh Git.
The current frontend changes are local and uncommitted.
