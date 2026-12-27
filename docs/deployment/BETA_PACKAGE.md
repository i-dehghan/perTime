# PerTime 1.0.0-beta.29 — Technical release candidate

This is the actual PostgreSQL-backed product package, not a local sample.
It includes the built Angular PWA for all three panels and the framework-dependent
.NET 10 API binary. The local SQLite workspace is compiled out. No secret,
certificate, database, external payment credential or user data is inside.

## Run in an authorized isolated environment

- Install the supported ASP.NET Core 10 runtime and use a separately provisioned
  PostgreSQL 17 database. The source repository also includes the tested
  Docker/Compose release setup.
- Verify the archive SHA-256 checksum first. Extract it to a private deployment
  directory, set environment variables securely and use an HTTPS certificate.
  Example names in `release.env.example` are placeholders only; never commit
  populated values. See `DEPLOYMENT.md` and `OPERATIONS.md`.
- Explicitly apply identity and operations migrations against the approved target
  (in the documented Development migration command context); do not automatically
  migrate or overwrite data. Then run the API in Production with
  `Web__Root` set to the extracted `web` directory and the secure
  `ASPNETCORE_URLS`, Kestrel certificate and PostgreSQL connection configuration.
- Open the actual HTTPS product URL and select the customer, business or admin
  panel. Production access requires verified authentication.

This candidate is not a published production release. Isolated test checkout is available only in explicitly configured Staging/Development (see PAYMENTS.md in this package). Actual OTP and reminder
SMS activation, payment gateway and merchant credentials, explicit production
admin provisioning, approved production environment and complete release
acceptance remain separate gates. No SMS or financial transaction has been
executed by the development checks. Do not expose it publicly until approved.

## Initial administrator

The production API never grants administrator rights through sign-up or a
requested role during OTP verification. Once the owner has explicitly approved
the target account and its real OTP-verified customer/provider registration, an
authorized database operator can run the one-time bootstrap command. It accepts
only an existing globally registered account, refuses a second administrator,
is idempotent and stores a singleton audit. There is no public bootstrap endpoint.

```sh
# Obtain explicit approval, configure secure connection separately, and do not echo the mobile.
# Pass these variables only to the one-shot process, not the normal app service.
export Release__AllowInitialAdminBootstrap=true
# Set Release__InitialAdminMobile securely to the approved, verified mobile.
dotnet PerTime.Api.dll --bootstrap-initial-admin
unset Release__AllowInitialAdminBootstrap Release__InitialAdminMobile
```

Actual administrator provisioning against production is not performed by
development or CI. The regression uses only synthetic fixture accounts.

## Optional licensed IranSans typography

Vazirmatn is the owner-approved standard font. The default archive contains it, not proprietary font files.
With an appropriate IranSans webfont license for PerTime, create the private
directory `apps/web/.licensed-fonts/` outside version control. Supply original,
authorized regular and bold files as `regular.woff2` and `bold.woff2` (either may
instead use `.woff`), together with the original project-specific
`FontLicense.txt`. Follow all applicable license conditions, including any
required site metadata. A public GitHub copy is not evidence of permission.

From `apps/web`, run `npm ci` and `npm run build:licensed-font`. The output is
separate at `dist/licensed-admin/browser`; the generated CSS selects regular
and bold across all panels, and the PWA caches the local fonts and notice.
Do not upload this private build to public GitHub or public CI artifacts.
Validate the authorized output separately before deploying and use it only
within the scope of the license. The default `npm run build` and Docker build
continue to use the owner-approved Vazirmatn without these files.


## Local acceptance with populated sample accounts

The owner requested a populated PostgreSQL environment before SMS provisioning:
each valid mobile number is its own account, the generated four-digit code
prefills the verification screen and still requires explicit confirmation,
and the administrator signs in with an operator-configured username/password.
These shortcuts never run in Production, over public hosts, against a real
database or with external SMS enabled. The normal production OTP remains
unchanged. A distinct loopback, disposable database is required and the app
uses its actual production-shaped APIs and data model.

After extracting the beta package, provision a dedicated local PostgreSQL
server, .NET 10 runtime and local HTTPS PFX certificate. Set these environment
variables privately (never paste actual passwords into source control):

```sh
export PERTIME_ALLOW_DISPOSABLE_DATABASES=1
export PGHOST=127.0.0.1 PGPORT=5432 PGUSER=pertime
# Set PGPASSWORD securely.
export Identity__OtpKey="$(openssl rand -base64 32)"
export Identity__SandboxAdminUsername=iman
# Set Identity__SandboxAdminPassword to the owner-specified password securely,
# or omit it and enter it at the private terminal prompt.
# Set ASPNETCORE_Kestrel__Certificates__Default__Path and
# ASPNETCORE_Kestrel__Certificates__Default__Password securely.
bash run-local-acceptance.sh ./PerTime.Api.dll ./web pertime_sandbox_delivery
```

Open https://127.0.0.1:8443 (trust the local certificate on the test device).
The runner creates only the named isolated sandbox DB if absent, applies both
non-destructive migration histories, idempotently inserts sample records, and
starts the actual compiled app in Staging. It enables the isolated test payment
gateway, not a real merchant processor. No real messages are sent. Existing
synthetic records are preserved on rerun. Set the same OTP key for subsequent
runs when appropriate.

Sample customer: `09000001001` (six consent-scoped businesses).
Sample business owners: `09000002001` auto repair, `09000002002` oil service,
`09000002003` barber, `09000002004` salon,
`09000002005` dental and `09000002006` physiotherapy.
The sample administrator is a separate pre-seeded account, not an automatically
granted role; the operator sets its username/password externally. A new customer
or provider number creates a distinct account with no inherited relationships.
No real customer information, tariff or plan price is invented.

### Angular dev server on port 4200

When running the API and Angular in separate processes, use the backend's
actual HTTPS origin as `PERTIME_API_TARGET` before starting Angular.
For the local acceptance launcher the default is `https://127.0.0.1:8443`.
From `apps/web` on Windows PowerShell:

```powershell
$env:PERTIME_API_TARGET = "https://localhost:8443"
npm start
```

Use `https://localhost:4200`, not HTTP, for credential/session testing.
The browser's `/api/v1/identity/access-mode` URL stays on port 4200 by design;
the dev proxy forwards it to the API. A direct API 404 means the backend is
outdated or the legacy workspace is running: use the acceptance launcher with
`Demo__Enabled=false` and `Workspace__Enabled=false`. A status response with
`testAuthentication:false` means the temporary sandbox authentication is
not enabled on the backend. Do not relax production authentication or CORS to
fix local proxy routing.


### One-click source-development startup (after Git pull)

The separate full PostgreSQL acceptance workflow uses the
`PerTime.PostgresAcceptance` profile in Visual Studio or
`dotnet run --project apps/backend/src/Hosts/PerTime.Api --launch-profile PerTime.PostgresAcceptance` from the repository root. Start Docker Desktop unless a native local PostgreSQL connection is configured. Then run `npm start` in `apps/web`. Open
`https://localhost:4200`; both use the same configured default API origin
`https://localhost:8443`. No manual PowerShell variables are necessary.

The developer launcher auto-provisions an isolated local PostgreSQL container
when none is configured, applies the existing migrations, inserts the fictional
catalog once, generates a private local OTP key, prefills the server-generated four-digit fixture OTP and requires confirmation, and enables the test
gateway. It supports the owner-designated test administrator with an isolated
salted verifier, never a plaintext password in Git. For an existing native
loopback PostgreSQL instance, place its connection in the ignored
`apps/backend/src/Hosts/PerTime.Api/appsettings.Local.json`; it creates or
reuses only a dedicated `pertime_sandbox_*` database. It cannot use a remote
database or Docker daemon. The first run may take a moment as Docker downloads
the image and the schema is populated.

The automatic launcher is excluded from the compiled Release package; the
unchanged explicit acceptance instructions above apply to that package.


### Temporary SQLite source-development profile

The default `PerTime.Api` Debug launch profile now runs a separate local SQLite
file automatically, with no Docker, PostgreSQL installation or PowerShell
environment variable setup. Run the normal backend and `npm start`; open
`https://localhost:4200`. The default local profile disables Kavenegar and autofills a backend-generated
four-digit code; the user must still confirm it. Actual backend OTP verification and unique mobile
accounts, seeded granted relationships, provider scoping and configured
test administrator work in this profile. Data persists locally and the seed
does not overwrite it. SQLite 3.53.4 is pinned locally instead of the affected
native package. Production Release still excludes SQLite and all test
authentication. The separate PostgreSQL acceptance profile remains available
for the full product flows such as SMS wallet, test checkout and central support.
