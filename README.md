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

The active client delivery path is Angular PWA. Native Flutter work is paused.

To preview the installable build on this computer, run these commands from
`apps/web` and open `http://127.0.0.1:4173/`.

```sh
npm ci
npm run build
python3 -m http.server 4173 --bind 127.0.0.1 --directory dist/admin/browser
```

The service worker prefetches the app shell. API data is outside its cache.
The standard Angular development server uses the development configuration.

Run the full backend integration check after `dotnet build` with
`bash apps/backend/tests/integration.sh`. It uses Docker Compose and a temporary
PostgreSQL database, checks readiness before and after stopping PostgreSQL,
and removes the isolated test environment.
