# PerTime 1.0.0-beta.11 — Technical release candidate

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

The default archive contains the OFL fallback, not proprietary font files.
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
continue to use the free fallback without these files.
