# Release infrastructure (Stage 53)

The release image builds Angular and .NET 10 using pinned Node/.NET base tags and
locked dependencies, including a separate release lock that excludes the SQLite/local workspace implementation, then serves the compiled PWA and real PostgreSQL API on the
same direct HTTPS Kestrel origin in a non-root runtime. Production does not serve
Swagger/OpenAPI, the local workspace, sample login or static design galleries.
The actual release binary cannot run the local workspace, even if configured in Development. The production-shaped host is configurable through `Web__Root`; legacy
`Preview__WebRoot` works only in Development. The manifest, index and service
worker metadata revalidate rather than being cached indefinitely.

The Compose release definition is a candidate for an isolated environment, **not
a deployed service**. PostgreSQL has a persistent volume and is not published to
the host. The HTTPS app binds loopback by default. Its certificate is mounted
read-only and must be readable by the container's `app` UID. Do not mount real
customer data or use an existing production DB for the commands below. Set
credentials through approved secret storage, never in the repository. No actual
SMS or payment activation is included.

## Isolated release candidate setup

1. Copy `infrastructure/release.env.example` to an ignored
   `infrastructure/.env.release`. Configure a dedicated PostgreSQL password and
   the connection string against hostname `postgres`, a random Base64 key at
   least 32 bytes, and a valid TLS PFX path/password. Restrict its file permission;
   do not reuse real credentials.
2. Build the image; start only the isolated PostgreSQL instance.

```sh
docker compose --env-file infrastructure/.env.release -f infrastructure/compose.release.yaml build app
docker compose --env-file infrastructure/.env.release -f infrastructure/compose.release.yaml up -d postgres
```

3. After a backup and explicit approval for the target database, run the two
   opt-in migration jobs. They are never automatically run by the app.

```sh
docker compose --env-file infrastructure/.env.release -f infrastructure/compose.release.yaml run --rm migrate-identity
docker compose --env-file infrastructure/.env.release -f infrastructure/compose.release.yaml run --rm migrate-operations
docker compose --env-file infrastructure/.env.release -f infrastructure/compose.release.yaml up -d app
```

4. Verify `/health/live`, `/health/ready` and the product at the configured HTTPS
   origin. Admin account provisioning and actual OTP delivery require separate
   approved operations. Do not expose a public endpoint before release gates are
   cleared. Never use `down --volumes` on a database with durable data.

## CI

Foundation runs the existing checks and full-history secret scanner. Release
validation adds the actual isolated PostgreSQL+HTTPS+Chromium suite and builds
the release image; the container test asserts the HTTPS shell, manifest/service
worker, no production Swagger, protected API and non-root UID. It does not publish
images, push customer data, deploy, charge or send SMS. The local cloud host has no
Docker engine, so actual container execution is verified by hosted CI, not falsely
reported as local. Public registry metadata for the three exact build/runtime
image tags was checked before the Dockerfile was created.

CI failure is a release blocker. Production exposure, TLS trust, proxy trust
(if a reverse proxy is introduced), database backups/restore, production
monitoring, external service configuration and user approval remain release gates.
