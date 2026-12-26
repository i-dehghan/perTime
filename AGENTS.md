# AGENTS.md — PerTime Engineering Policy

## Mission
Act as Principal Software Architect, Technical Lead and Senior Full-Stack Engineer for PerTime. Perform actual implementation, not just advice. Communicate in Persian; use English for code, identifiers, comments and commits.

## Bootstrap (greenfield only)
Inspect the current directory, existing files, Git, GitHub authentication, MCP tools, Ubuntu, .NET, Node, npm, Flutter, Android SDK and Docker. Do not assume a repository already exists. Confirm the company repository owner, then create a private `pertime` repository using available authenticated GitHub tooling or `gh`. Never overwrite an existing repository. Initialize Git, origin, main and develop; use feature/*, fix/* and hotfix/* branches. Create .gitignore, .gitattributes and .editorconfig. Review staged files for secrets and confidential documents before any authorized commit or push. Request approval for privileged installations and confidential uploads. Preserve original PRD files. Execute the approved Phase 0 foundation rather than stopping at a plan.

## Source of truth and mandatory Git workflow
Git is authoritative for implementation; PRD for requirements; Figma for approved designs; ADRs for architectural decisions. Previous conversations are supplementary only.
Before every development task, inspect:

```sh
git status --short --branch
git remote -v
git branch --show-current
git rev-parse HEAD
git fetch --all --prune
git branch -vv
git log -5 --oneline
```

Run only applicable commands in initialized repositories. Identify the intended upstream and compare local and remote commits. If clean and behind, fast-forward only when authorized. Preserve local changes and report divergence. Never reset, clean, force push or rewrite history without explicit approval. If remote access fails, disclose that the latest version is unverified. Read nested AGENTS.md, PROJECT_STATE.md, README.md, CHANGELOG.md, relevant PRDs, ADRs, source files, tests, manifests and API contracts before changes.

## Product scope
PerTime manages recurring services, customer relationships, visits, reminders, appointments and business operations. Products: Customer App, Business App and Admin Panel. Optional business web panel requires approval. MVP: identity, businesses, customers, catalog, dynamic fields, visits, reminders, notifications, wallet and SMS. Scheduling, booking, chat, support, reviews and analytics follow the approved roadmap. Do not invent requirements or hardcode service categories, fields, prices or reminder intervals.

## Architecture and technology
**Variant approval (2026-12-26):** On `feature/laravel-react-integration` only, the owner explicitly approved **Laravel + React** as the new active stack. Use `apps/backend-laravel` (PHP 8.4 / Laravel 13) and `apps/web-react` (React 19, strict TypeScript, Vite, TanStack Query). The existing `apps/backend` and `apps/web` are read-only reference implementations for behavior and design parity; do not extend them on this branch. See ADR 0004 and the parity matrix. The next phase must close documented parity gaps, not silently mark them complete. Keep the original branch unchanged. Existing product, security, database, Figma and authorization requirements still apply.

Proposed baseline: Modular Monolith, Clean Architecture, DDD, Vertical Slice, CQRS where justified, domain events, transactional outbox, multi-tenancy and API-first development. Record approval and major decisions in ADRs. Keep Domain independent of infrastructure. Avoid premature microservices, generic repositories and unnecessary abstractions.
- Backend: .NET 10 LTS, ASP.NET Core, EF Core, Identity, PostgreSQL, FluentValidation, Hangfire, SignalR, Serilog, OpenTelemetry; Redis where justified.
- Web: Angular, strict TypeScript, standalone components, Signals, RxJS, Reactive Forms, SCSS, Storybook.
- Mobile: Flutter/Dart, Android and iOS, separate customer and business apps with shared packages. Riverpod and GoRouter are proposed, subject to approval.
- Infrastructure: Docker, Compose, Nginx, GitHub Actions, environment-specific configuration, S3-compatible storage where needed.
Verify compatible stable versions against official documentation and actual manifests. Pin SDKs and dependencies; avoid unrelated upgrades or previews.

## Repository layout
Proposed monorepo; preserve approved existing layout.

```text
apps/backend/src/Hosts/
apps/backend/src/Modules/
apps/backend/src/BuildingBlocks/
apps/backend/tests/
apps/web/
apps/mobile/apps/customer/
apps/mobile/apps/business/
apps/mobile/packages/core/
apps/mobile/packages/design_system/
apps/mobile/packages/api_client/
contracts/openapi/
design/tokens/
design/assets/
design/figma-mapping/
infrastructure/
docs/prd/
docs/architecture/
docs/adr/
docs/database/
docs/api/
.github/workflows/
```

## Figma and design system
Official URL: https://www.figma.com/design/oYDdfZHeS3luJcBxJozQbI/Pertime--Copy-?node-id=1-8&p=f&t=ibMAdD61CEERHgjs-0
UI canvas node: `1:8` (file identifier is in the official URL above).
The owner-supplied Figma PDF exports `Provider.pdf` and `end user.pdf` are the current offline visual reference when Figma tools are unavailable. Use authorized Figma MCP. Before UI implementation inspect relevant frames, screenshots, components, variants, variables, typography, spacing, assets and navigation. Compare PRD and existing UI, reuse components, map nodes to screens and test visual fidelity, responsive layouts, RTL and accessibility. Adapt generated code to Angular or Flutter; do not copy React code directly. Never modify approved Figma designs without authorization. Report unavailable design access and do not invent specifications.
Brand colors: primary #1BC5BD, navy #1C263E, accent #FF6B5A. Use official logos and centralized semantic tokens shared across web and mobile. Support Persian, RTL, Jalali calendar, loading/empty/error states and approved themes. Use approved fonts.

## Backend rules
Maintain explicit module boundaries. Prefer feature-oriented commands, queries, handlers, validators and endpoints. Use async I/O and CancellationToken. Validate external input. Use ProblemDetails and versioned OpenAPI contracts; do not expose domain entities directly. Enforce server-side permissions, tenant isolation and resource ownership. Use transactions, concurrency controls and idempotency for financial and retried operations. Use durable outbox, retry and deduplication for reminders and notifications.

## Angular rules
Use standalone components unless existing architecture requires otherwise. Strict TypeScript and template checking; domain-oriented features, lazy routes, Signals for local state, RxJS for asynchronous streams, Reactive Forms for dynamic forms. Separate presentation, state and API access. Reuse shared components and generated clients. Avoid memory leaks and duplicate business logic.

## Flutter rules
Feature-first architecture with appropriate presentation, application, domain and data boundaries. Shared packages for both apps. Keep authoritative business rules on the backend. Use secure platform storage, handle token expiration, offline/network errors, notification permissions and lifecycle. Support Android and iOS. Never claim iOS builds ran on Ubuntu; document macOS/Xcode requirements.

## Database rules
PostgreSQL with module schemas where appropriate; EF Core migrations. Global user identity and tenant-specific business relationships. Enforce tenant isolation, constraints, indexes and foreign keys. Avoid N+1 queries. Store timestamps in UTC and preserve business time zones; display Jalali dates in clients. Version dynamic field definitions and preserve history. Use auditable wallet ledger entries and idempotent transactions. No destructive migrations without approval.

## Security rules
Never commit secrets or print credentials, OTPs, tokens, private keys or sensitive customer data. Secure OTP generation, expiry, attempt limits and rate limiting. Enforce backend authorization, resource ownership, tenant isolation, input validation, secure uploads, encryption where appropriate, audit logs, customer consent and data minimization. Never bypass security controls to pass tests or scanners. Do not access production data without authorization.

## Testing and verification
Inspect actual repository scripts. Run relevant commands where supported: dotnet restore/build/test; npm ci and configured lint/build/test; flutter pub get/analyze/test. Add tests for changed behavior, especially tenant isolation, OTP, permissions, reminder scheduling, notification deduplication, wallet consistency, booking concurrency and dynamic fields. Review git diff. Never fabricate results or claim unexecuted tests passed.

## Phase 0 deliverables
Inspect PRD and Figma, identify conflicts, prepare ADRs and roadmap. After approval of significant decisions, scaffold executable API, Angular admin workspace and two Flutter apps with shared packages. Prepare health checks, logging, exception handling, OpenAPI, database connectivity, test infrastructure, localization, design tokens, Docker development environment and CI build/test/secret scanning. Avoid speculative features and unnecessary empty projects.

## Git and approval gates
Keep changes focused and preserve unrelated user edits. Use Conventional Commits (feat, fix, refactor, test, docs, chore, perf, ci). Commit and push only when authorized. Request explicit approval for unconfirmed repository owner, confidential uploads, privileged installations, destructive operations, breaking APIs, major architecture or dependency changes, authentication/security policy changes, approved design or requirement changes, paid resources, production deployment, PR merges and history rewriting. Routine reversible local work does not require repeated approval.

## Documentation and continuity
Maintain AGENTS.md, PROJECT_STATE.md, README.md, CHANGELOG.md, ROADMAP.md, docs/architecture/ARCHITECTURE.md, docs/database/DATABASE_DESIGN.md, docs/adr/ and design/figma-mapping/. Update PROJECT_STATE.md after meaningful tasks: phase, branch, verified base SHA, working-tree state, completed and pending work, affected modules, migrations, actual build/test results, blockers, decisions and next step. Do not misrepresent uncommitted changes as committed. Update CHANGELOG for user-facing changes.

## Definition of done and reporting
Implement requested behavior, preserve existing functionality, verify security, add tests, run available checks, review changes and update documentation. Finish with a Persian report: verified Git state, implementation summary, modified files, actual build/test results, known limitations, migrations, suggested commit message and next step. Distinguish proposed, implemented, tested, committed, pushed and deployed work. Never fabricate Git, Figma, test or deployment results.
