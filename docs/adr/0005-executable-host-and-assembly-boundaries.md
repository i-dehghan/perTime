# ADR 0005: executable host and enforceable assembly boundaries

## Context

The stage-58 typed application ports removed production EF queries from HTTP
handlers but the API executable still compiled 52 C# files (5,126 lines):
HTTP handlers, credentials, worker implementations, provider clients, the local
SQLite persistence model and configuration lived in one assembly. Folder names
alone could not stop dependencies from leaking between layers.

## Decision

Keep the approved .NET 10 modular monolith, API routes, PostgreSQL schema,
SQLite acceptance flow and deployment entrypoint. Enforce the layer direction by
project references.

- `PerTime.Identity.Domain` and `PerTime.Operations.Domain`: pure entities,
  value objects and rules, no package or external project references.
- `PerTime.Identity` and `PerTime.Operations`: application use cases, ports,
  and DTOs, each references only its Domain. Keep the existing CLR namespaces
  for source compatibility and the existing EF entity names for migration
  compatibility.
- `PerTime.Identity.Postgres` and `PerTime.Operations.Postgres`: EF adapters,
  existing migrations and transaction ownership. Operations registers its
  scoped implementations by context; it cannot reference presentation,
  executable host, local storage, or notification workers.
- `PerTime.Presentation.Http`: input validation, status/DTO mapping, HTTP
  authentication, WebSocket transport, and context endpoints, with references
  to both application assemblies and only the existing image decoder package.
  HTTP reads only the public push configuration, never the worker's private
  signing configuration.
- `PerTime.NotificationAdapters`: provider clients and background workers,
  referencing application contracts and pure push-protocol implementation,
  not concrete PostgreSQL adapters.
- `PerTime.Push.Protocol`: provider endpoint validation and encryption
  shared by the persistence and delivery adapters; no HTTP runtime or EF.
- `PerTime.Hosting`: explicit composition, environment configuration,
  infrastructure registration, database administration and readiness checks.
- `PerTime.LocalWorkspace`: local SQLite schema, synthetic fixture resources,
  local guards and acceptance flows organized by feature. Conditional project
  reference excludes it physically from the production package.
- `Hosts/PerTime.Api`: executable composition entrypoint (Program.cs,
  launch settings, application config and package manifest). No DbContext,
  queries, worker implementations, business endpoint code or local fixtures.

No HTTP adapter directly references a concrete persistence adapter. No
application or domain projects reference a host, provider, or HTTP framework.
No schema/migration edits or dependency version upgrades.

## Verification

Enforce the project-reference graph and source imports with
`apps/backend/tests/check-architecture.py`; verify actual assembly references,
scoped DI binding and application behavior with the architecture checks.
Verify the release output excludes both SQLite binaries and the entire local
assembly. Existing functional and database acceptance tests remain authoritative.

## Scope and consequences

This is real assembly-level dependency separation, not a microservice
conversion. Operations still uses one transactional database adapter and
one pure operations domain assembly containing its bounded contexts. Further
per-context assembly ownership and aggregate/repository extraction can be
incremental once invariants and integration boundaries have been tested.
The local SQLite adapter retains legacy storage/transport details inside its
explicit isolation boundary; it is not presented as production DDD parity.
