# PerTime | پرتایم

Recurring services, appointments, businesses, relationships and customer
operations. Persian RTL, Jalali dates and three independent role portals.

## Laravel + React variant

This branch is the explicitly approved independent implementation of PerTime in
Laravel and React. The [.NET/Angular baseline](https://github.com/i-dehghan/perTime/tree/feature/phase-zero-integration)
remains unchanged. The old source directories in this checkout are reference
only; do not start their servers for this variant.

| Active component | Location |
|---|---|
| Laravel 13 / PHP 8.4 API | `apps/backend-laravel` |
| React 19 / strict TypeScript / Vite | `apps/web-react` |
| Design references | `end user.pdf`, `Provider.pdf` |
| Persian architecture review | [راهنمای معماری](docs/architecture/LARAVEL_REACT_OVERVIEW_FA.md) |
| Architectural decision | [ADR 0004](docs/adr/0004-laravel-react-variant.md) |
| Verified implementation scope | [Parity matrix](docs/migration/LARAVEL_REACT_PARITY.md) |

## Run locally (SQLite, no Docker)

Requirements: PHP 8.4 with PDO SQLite, mbstring, OpenSSL, curl, intl and XML;
Composer 2; Node version in `.nvmrc`; npm. PHP must be executable on PATH.
From the repository root:

```sh
cd apps/backend-laravel
composer setup
php artisan serve --host=127.0.0.1 --port=8080
```

Open a second terminal at the repository root:

```sh
cd apps/web-react
npm ci
npm run dev
```

Open [http://localhost:4200](http://localhost:4200). The Vite proxy forwards
`/api` to localhost:8080. Customer, business and admin routes are linked from
the portal; each has its own server-side session. For normal local login, the fresh `.env.example` uses generated four-digit
fixture OTP (loopback only); the backend returns the synthetic code so the
React verification field can prefill it. Click confirm to complete the
challenge. For existing ignored local `.env` files created before this change,
ensure `PERTIME_LOCAL_TEST_AUTH=true` and `PERTIME_KAVENEGAR_OTP_ENABLED=false`
for the isolated SQLite acceptance environment. Never use these settings in
production. No SMS is sent in fixture mode. Live mode must be explicitly
enabled and always requires manual SMS code entry.

To populate a **new disposable SQLite database** only:

```sh
php artisan db:seed --class=DevelopmentSeeder
```

Synthetic accounts and 14 businesses are fictional; never send real messages
to the fixture identifiers. See the backend README for local/live mode and
[three independent panel deployment](docs/deployment/LARAVEL_INDEPENDENT_PANELS.md).

For admin, use a unique local password and this command (hidden prompts):

```sh
php artisan pertime:admin iman
```

Start the optional internal reminder/capacity scheduler in a third terminal
inside `apps/backend-laravel`:

```sh
php artisan schedule:work
```

## Verification

```sh
# from apps/backend-laravel
composer test
composer audit
# from apps/web-react
npm test
npm run build
# E2E and PWA smoke instructions: apps/web-react/README.md
```

PostgreSQL is the production-facing target; use a new dedicated database
configured in the protected backend `.env`. Never reuse the .NET database or
load development fixtures into a shared database. Keep APP_KEY and real OTP
credentials out of Git. Local sandbox payments cannot be used outside local
acceptance. The private OTP configuration file is used only when live OTP is explicitly
enabled. Reminder SMS, Web Push and real gateway services remain disabled
until explicitly authorized and configured.

## Delivery policy

No deployment, live SMS, real monetary transactions or data migration has
been performed in this branch. Review the parity matrix before treating it as
a substitute for the baseline. Use normal commits and this branch only.
