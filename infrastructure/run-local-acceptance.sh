#!/usr/bin/env bash
# Run only against an explicitly named, isolated loopback PostgreSQL instance.
# The same compiled PostgreSQL-backed product is used; external messaging and real payments are off.
set -euo pipefail

[[ "${PERTIME_ALLOW_DISPOSABLE_DATABASES:-}" == 1 ]] || { echo 'Set PERTIME_ALLOW_DISPOSABLE_DATABASES=1 for the dedicated local PostgreSQL server.' >&2; exit 2; }
[[ $# == 3 ]] || { echo 'Usage: run-local-acceptance.sh API_DLL WEB_DIRECTORY pertime_sandbox_DATABASE' >&2; exit 2; }
api=$(realpath "$1"); web=$(realpath "$2"); db=$3
[[ -f "$api" && -f "$web/index.html" && "$db" =~ ^pertime_sandbox_[a-z0-9_]+$ ]] || exit 2
[[ "${PGHOST:-}" == 127.0.0.1 && "${PGHOSTADDR:-127.0.0.1}" == 127.0.0.1 ]] || { echo 'Loopback PostgreSQL is required.' >&2; exit 2; }
[[ -z "${PGSERVICE:-}" && -z "${PGSERVICEFILE:-}" ]] || exit 2
: "${PGPORT:?Set the dedicated PostgreSQL port}"
: "${PGUSER:?Set the dedicated PostgreSQL user}"
: "${PGPASSWORD:?Set the dedicated PostgreSQL password securely}"
[[ "$PGPORT" =~ ^[0-9]{1,5}$ && "$PGUSER" =~ ^[A-Za-z0-9_]+$ ]] || exit 2
: "${Identity__OtpKey:?Set a private Base64 OTP key (minimum 32 bytes)}"
export Identity__SandboxAdminUsername="${Identity__SandboxAdminUsername:-iman}"
if [[ -z "${Identity__SandboxAdminPassword:-}" ]]; then
  read -rsp 'Acceptance administrator password: ' Identity__SandboxAdminPassword
  printf '\n'
  export Identity__SandboxAdminPassword
fi
: "${Identity__SandboxAdminPassword:?Administrator password is required}"
: "${ASPNETCORE_Kestrel__Certificates__Default__Path:?Set local HTTPS PFX path}"
: "${ASPNETCORE_Kestrel__Certificates__Default__Password:?Set local HTTPS PFX password securely}"
[[ -f "$ASPNETCORE_Kestrel__Certificates__Default__Path" ]] || exit 2
port=${PERTIME_ACCEPTANCE_HTTPS_PORT:-8443}
[[ "$port" =~ ^[0-9]{1,5}$ && "$port" -ge 1024 && "$port" -le 65535 ]] || exit 2
here=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)
export Demo__Enabled=false Workspace__Enabled=false
export Kavenegar__OtpEnabled=false Kavenegar__ReminderEnabled=false Kavenegar__ReconciliationEnabled=false
export Identity__SandboxEnabled=false Payments__SandboxEnabled=false
export Identity__SandboxAdminMobile="+989000009999"
export Web__Root="$web" ASPNETCORE_URLS="https://127.0.0.1:$port"
quoted_password=${PGPASSWORD//\"/\"\"}
export ConnectionStrings__PerTime="Host=127.0.0.1;Port=$PGPORT;Username=$PGUSER;Password=\"$quoted_password\";Database=$db"
# Create only the explicitly named sandbox database if absent, never drop or truncate.
if [[ $(psql -X -h 127.0.0.1 -p "$PGPORT" -U "$PGUSER" -d postgres -Atc "select 1 from pg_database where datname='$db'") != 1 ]]; then
  createdb -h 127.0.0.1 -p "$PGPORT" -U "$PGUSER" "$db"
fi
export DOTNET_ENVIRONMENT=Development ASPNETCORE_ENVIRONMENT=Development
dotnet "$api" --migrate-identity
dotnet "$api" --migrate-operations
export DOTNET_ENVIRONMENT=Staging ASPNETCORE_ENVIRONMENT=Staging
bash "$here/seed-synthetic-data.sh" "$db"
export Identity__SandboxEnabled=true Payments__SandboxEnabled=true
echo "PerTime acceptance: https://127.0.0.1:$port"
echo 'Sample data and test-only sign-in are enabled. No actual SMS, merchant calls or production data.'
exec dotnet "$api"
