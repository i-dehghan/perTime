# PerTime

PerTime manages recurring services, visits and reminders.

Run the API from the repository root with .NET SDK 10.0.115.

```sh
dotnet restore --locked-mode
ASPNETCORE_ENVIRONMENT=Development dotnet run --project apps/backend/src/Hosts/PerTime.Api --urls http://127.0.0.1:5080
PERTIME_TEST_URL=http://127.0.0.1:5080 bash apps/backend/tests/smoke.sh
```

Set `ConnectionStrings__PerTime` locally to enable PostgreSQL readiness. The
Compose service in `infrastructure/compose.yaml` reads development credentials
from the environment. The smoke test defaults to readiness HTTP 503. Set
`PERTIME_EXPECTED_READINESS=200` when the database is running and configured.

The Angular admin shell is in `apps/web`. Use the Node version from `.nvmrc`
and run `npm ci` followed by `npm run build` in the workspace.

The Flutter customer and business shells are in `apps/mobile/apps`. Each has a
Persian RTL widget smoke test and uses the shared `pertime_design_system` package.
The Flutter manifests pin 3.44.0. Android and iOS runner scaffolding remains
pending. Android builds need the Android SDK, and iOS builds need macOS and Xcode.

Run the full backend integration check after `dotnet build` with
`bash apps/backend/tests/integration.sh`. It uses Docker Compose and a temporary
PostgreSQL database, checks readiness before and after stopping PostgreSQL,
and removes the isolated test environment.
