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

To preview the installable build with the API, build Angular with `npm run build`
from `apps/web`. Then run the combined preview from the repository root and open
`http://127.0.0.1:5080/`.

```sh
ASPNETCORE_ENVIRONMENT=Development \
  Preview__WebRoot="$PWD/apps/web/dist/admin/browser" \
  dotnet run --project apps/backend/src/Hosts/PerTime.Api --urls http://127.0.0.1:5080
```

The preview serves the app and versioned API from one origin. The status panel
shows PostgreSQL readiness and can retry the connection. The app shell is cached
by the service worker. API responses are fetched live. The Angular development
server proxies API requests to the same loopback API port.

For the combined local browser preview, build .NET and Angular, then run
`bash infrastructure/preview.sh` from the repository root.

- Angular: `http://127.0.0.1:5082/`
- Swagger UI: `http://127.0.0.1:5082/swagger/index.html`
- Adminer: `http://127.0.0.1:5083/`

In Adminer select PostgreSQL, use host `postgres`, database `pertime` and
username `pertime`. The preview generates the password in the owner-readable
`.tooling/browser-preview.env` file. The Compose project uses a dedicated
database volume and the preview applies the identity migration before serving.

Run the full backend integration check after `dotnet build` with
`bash apps/backend/tests/integration.sh`. It uses Docker Compose and a temporary
PostgreSQL database, checks readiness before and after stopping PostgreSQL,
and removes the isolated test environment.

The versioned API exposes `POST /api/v1/identity/mobile-format` with a
`{"mobile":"..."}` body. HTTP 204 indicates valid syntax. HTTP 400 carries
the `mobile` field error. Account verification is a separate step.
