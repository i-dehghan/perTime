#!/usr/bin/env bash
# Explicitly populate an already migrated, disposable PostgreSQL database for acceptance testing.
# This is not a migration or a production startup action. Credentials must come from the operator.
set -euo pipefail

fail() { printf '%s\n' "$1" >&2; exit 2; }
[[ "${PERTIME_ALLOW_DISPOSABLE_DATABASES:-}" == 1 ]] || fail 'Explicit disposable database opt-in is required.'
[[ "${ASPNETCORE_ENVIRONMENT:-}" == Development || "${ASPNETCORE_ENVIRONMENT:-}" == Staging ]] ||
  fail 'Synthetic data can be seeded only in Development or Staging.'
[[ -z "${DOTNET_ENVIRONMENT:-}" || "$DOTNET_ENVIRONMENT" == Development || "$DOTNET_ENVIRONMENT" == Staging ]] ||
  fail 'Conflicting production environment is not allowed.'
[[ "${PGHOST:-}" == 127.0.0.1 ]] || fail 'Explicit loopback PostgreSQL host (127.0.0.1) is required.'
db=${1:-}
[[ $# == 1 && "$db" =~ ^pertime_(test|sandbox)_[a-z0-9_]+$ ]] ||
  fail 'Supply a disposable pertime_test_* or pertime_sandbox_* database name.'
for flag in Kavenegar__OtpEnabled Kavenegar__ReminderEnabled Kavenegar__ReconciliationEnabled; do
  [[ -z "${!flag:-}" || "${!flag}" == false || "${!flag}" == False || "${!flag}" == FALSE ]] ||
    fail 'Live SMS and reconciliation must remain disabled.'
done
[[ -z "${PGHOSTADDR:-}" || "$PGHOSTADDR" == 127.0.0.1 ]] || fail 'Non-loopback PGHOSTADDR is not allowed.'
[[ -z "${PGSERVICE:-}" && -z "${PGSERVICEFILE:-}" ]] || fail 'PostgreSQL service overrides are not allowed.'
[[ "${PGPORT:-5432}" =~ ^[0-9]{1,5}$ ]] || fail 'Invalid PostgreSQL port.'
[[ -n "${PGUSER:-}" ]] || fail 'Explicit PGUSER is required.'
here=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)
# Explicit parameters, no psql startup customization, no inferred database or credentials.
PGCLIENTENCODING=UTF8 psql -X -h 127.0.0.1 -p "${PGPORT:-5432}" -U "$PGUSER" -d "$db" \
  -v ON_ERROR_STOP=1 -v synthetic_seed_authorized=1 -f "$here/seed-synthetic-data.sql"
