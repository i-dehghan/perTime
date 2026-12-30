#!/usr/bin/env bash
# Full disposable local release validation. Never use a production PostgreSQL instance.
set -euo pipefail
repo=$(cd "$(dirname "${BASH_SOURCE[0]}")/../../.." && pwd)
cd "$repo"
: "${PERTIME_ALLOW_DISPOSABLE_DATABASES:?Set this explicitly to 1 for an isolated PostgreSQL server.}"
[[ "$PERTIME_ALLOW_DISPOSABLE_DATABASES" == 1 ]] || exit 2
export PGHOST=127.0.0.1
: "${PGPORT:?Set the local disposable server port.}"
: "${PGUSER:?Set the disposable PostgreSQL role (must be able to create databases).}"
: "${PGPASSWORD:?Set the disposable PostgreSQL password securely.}"
: "${PERTIME_CHROMIUM:?Set path to a Chromium executable.}"
[[ "$PGPORT" =~ ^[0-9]+$ && "$PGUSER" =~ ^[a-zA-Z0-9_]+$ ]] || exit 2
[[ -x "$PERTIME_CHROMIUM" ]] || exit 2
command -v psql >/dev/null; command -v createdb >/dev/null
python3 -c 'import playwright'
tag=$(openssl rand -hex 6)
identity="pertime_test_identity_$tag"
operations="pertime_test_operations_$tag"
auth="pertime_test_auth_$tag"
empty="pertime_test_empty_$tag"
sandbox_auth="pertime_sandbox_auth_$tag"
acceptance="pertime_sandbox_acceptance_$tag"
# PGPASSWORD already protects psql, while quoting semicolons and quotes for Npgsql.
quoted_password=${PGPASSWORD//\"/\"\"}
base="Host=127.0.0.1;Port=$PGPORT;Username=$PGUSER;Password=\"$quoted_password\""
for database in "$identity" "$operations" "$auth" "$empty" "$sandbox_auth" "$acceptance"; do createdb "$database"; done
# Databases are retained for audit/inspection; this never deletes or drops data.
printf 'Disposable test databases: %s %s %s %s\n' "$identity" "$operations" "$auth" "$empty"
dotnet restore --locked-mode -m:1
dotnet build --no-restore -m:1
ConnectionStrings__PerTime="$base;Database=$identity" dotnet run --no-build --project apps/backend/tests/PerTime.Identity.Checks -- --postgres
PERTIME_OPERATIONS_TEST_CONNECTION="$base;Database=$operations" dotnet run --no-build --project apps/backend/tests/PerTime.Operations.Checks
PERTIME_AUTH_TEST_CONNECTION="$base;Database=$auth" PERTIME_AUTH_SANDBOX_TEST_CONNECTION="$base;Database=$sandbox_auth" dotnet run --no-build --project apps/backend/tests/PerTime.Authentication.Checks
(
  cd apps/web
  npm ci --no-audit --no-fund
  npm run build
  node --test tests/*.test.mjs
  TZ=Asia/Tehran node --test tests/*.test.mjs
)
# Retain the actual mobile browser captures alongside the other synthetic evidence.
out="$(realpath -m "${PERTIME_TEST_ARTIFACTS:-/tmp/pertime-release-$tag}")"
mkdir -p "$out"
export PERTIME_TEST_ARTIFACTS="$out"
# The owner temporarily selected SQLite for the default developer launch.
bash infrastructure/check-sqlite-acceptance.sh "$repo/apps/backend/src/Hosts/PerTime.Api/bin/Debug/net10.0/PerTime.Api.dll" "$repo/apps/web/dist/admin/browser"
bash infrastructure/check-virtual-camera.sh "$repo/apps/backend/src/Hosts/PerTime.Api/bin/Debug/net10.0/PerTime.Api.dll" "$repo/apps/web/dist/admin/browser"
# Verify the debug launcher's automatic fresh isolated startup before packaging.
if [[ "${PERTIME_TEST_AUTO_DOCKER:-}" == 1 ]]; then
  bash infrastructure/check-auto-acceptance.sh "$repo/apps/backend/src/Hosts/PerTime.Api/bin/Debug/net10.0/PerTime.Api.dll" "$repo/apps/web/dist/admin/browser"
fi
# Browser acceptance runs against the actual non-workspace Release publish, not the debug host.
release_dir=$(mktemp -d /tmp/pertime-api-release.XXXXXX)
project=apps/backend/src/Hosts/PerTime.Api/PerTime.Api.csproj
dotnet restore "$project" --locked-mode -m:1 -p:IncludeLocalWorkspace=false
dotnet publish "$project" -c Release --no-restore -m:1 -p:IncludeLocalWorkspace=false -p:UseAppHost=false "-p:Version=$(cat VERSION)" -o "$release_dir"
bash infrastructure/check-release-package.sh "$release_dir"
PERTIME_READINESS_API_DLL="$release_dir/PerTime.Api.dll" PERTIME_READINESS_TEST_CONNECTION="$base;Database=$empty" bash infrastructure/check-schema-readiness.sh
bash infrastructure/check-initial-admin.sh "$empty" "$release_dir/PerTime.Api.dll" "$base;Database=$empty"
# Browser authentication is by ephemeral server-validated synthetic sessions, created only in the new test database.
sql(){ psql -d "$auth" -At -v ON_ERROR_STOP=1 "$@"; }
export PERTIME_TEST_BUSINESS
PERTIME_TEST_BUSINESS=$(sql -c "select \"Id\" from pertime.businesses where \"Name\"='Allowed business'")
[[ "$PERTIME_TEST_BUSINESS" =~ ^[a-zA-Z0-9-]+$ ]]
for role in customer provider admin; do
  case "$role" in
    customer) account=$(sql -c "select \"Id\" from pertime.accounts where \"Mobile\"='+989000000001'");;
    provider) account=$(sql -c "select \"OwnerAccountId\" from pertime.businesses where \"Id\"='$PERTIME_TEST_BUSINESS'");;
    admin) account=$(sql -c "select \"Id\" from pertime.accounts where \"Mobile\"='+989000000006'");;
  esac
  [[ "$account" =~ ^[a-zA-Z0-9-]+$ ]]
  token=$(python3 -c 'import secrets;print(secrets.token_urlsafe(32))')
  digest=$(printf %s "$token" | sha256sum | cut -d' ' -f1 | tr a-f A-F)
  id=$(python3 -c 'import uuid;print(uuid.uuid4())')
  sql -c "insert into pertime.account_sessions (\"Id\",\"AccountId\",\"Role\",\"TokenDigest\",\"IssuedUtc\",\"ExpiresUtc\") values ('$id','$account','$role','$digest',now(),now()+interval '1 hour')" >/dev/null
  export "PERTIME_TEST_${role^^}_TOKEN=$token"
done
scratch=$(mktemp -d)
chmod 700 "$scratch"
cleanup(){
  result=$?
  trap - EXIT
  if [[ -n ${front_pid:-} ]]; then kill "$front_pid" 2>/dev/null || true; wait "$front_pid" 2>/dev/null || true; fi
  if [[ -n ${host_pid:-} ]]; then kill "$host_pid" 2>/dev/null || true; wait "$host_pid" 2>/dev/null || true; fi
  # Only delete this run's generated temporary certificate/logs, never databases.
  rm -f "$scratch/key.pem" "$scratch/cert.pem" "$scratch/cert.pfx" "$scratch/host.log" "$scratch/front.log"
  rmdir "$scratch"
  exit "$result"
}
trap cleanup EXIT
pass=$(openssl rand -hex 16)
openssl req -x509 -newkey rsa:2048 -nodes -days 1 -subj '/CN=localhost' -keyout "$scratch/key.pem" -out "$scratch/cert.pem" >/dev/null 2>&1
openssl pkcs12 -export -out "$scratch/cert.pfx" -inkey "$scratch/key.pem" -in "$scratch/cert.pem" -passout "pass:$pass"
port=$(python3 -c 'import socket;s=socket.socket();s.bind(("127.0.0.1",0));print(s.getsockname()[1]);s.close()')
url="https://127.0.0.1:$port"
ConnectionStrings__PerTime="$base;Database=$auth" ASPNETCORE_ENVIRONMENT=Production Demo__Enabled=false Workspace__Enabled=false Kavenegar__OtpEnabled=false Kavenegar__ReminderEnabled=false Kavenegar__ReconciliationEnabled=false Payments__SandboxEnabled=false Web__Root="$repo/apps/web/dist/admin/browser" ASPNETCORE_URLS="$url" ASPNETCORE_Kestrel__Certificates__Default__Path="$scratch/cert.pfx" ASPNETCORE_Kestrel__Certificates__Default__Password="$pass" dotnet "$release_dir/PerTime.Api.dll" > "$scratch/host.log" 2>&1 & host_pid=$!
for attempt in {1..30}; do
  if curl -ksf "$url/health/ready" >/dev/null; then break; fi
  kill -0 "$host_pid" 2>/dev/null || exit 1
  sleep 1
done
curl -ksf "$url/health/ready" >/dev/null
test "$(curl -ks -o /dev/null -w '%{http_code}' "$url/openapi/v1.json")" = 404
test "$(curl -ks -o /dev/null -w '%{http_code}' "$url/swagger/index.html")" = 404
curl -ksf "$url/" | grep -q 'pertime-admin'
curl -ksf "$url/ngsw.json" >/dev/null
python3 apps/backend/tests/dashboard-design-browser.py --chromium "$PERTIME_CHROMIUM" --base "$url" --output "$out"
PERTIME_TEST_TOKEN="$PERTIME_TEST_ADMIN_TOKEN" python3 apps/backend/tests/admin-postgres-browser.py --chromium "$PERTIME_CHROMIUM" --base "$url" --output "$out" --catalog
python3 apps/backend/tests/visits-postgres-browser.py --chromium "$PERTIME_CHROMIUM" --base "$url"
python3 apps/backend/tests/pwa-postgres-browser.py --chromium "$PERTIME_CHROMIUM" --base "$url"
PERTIME_TEST_TOKEN="$PERTIME_TEST_PROVIDER_TOKEN" python3 apps/backend/tests/provider-postgres-browser.py --chromium "$PERTIME_CHROMIUM" --base "$url" --output "$out"
# Sandbox runs only on a fresh isolated copy of the synthetic data, never on the
# production-shaped test database or against an actual merchant.
kill "$host_pid"; wait "$host_pid" 2>/dev/null || true; host_pid=
sandbox="pertime_sandbox_$tag"
createdb -T "$auth" "$sandbox"
# Fresh scoped sessions: production PWA regression deliberately revokes its customer session.
for role in customer provider admin foreign_provider; do
  case "$role" in
    customer) account=$(psql -d "$sandbox" -At -c "select \"Id\" from pertime.accounts where \"Mobile\"='+989000000001'");auth_role=customer;;
    provider) account=$(psql -d "$sandbox" -At -c "select \"OwnerAccountId\" from pertime.businesses where \"Id\"='$PERTIME_TEST_BUSINESS'");auth_role=provider;;
    admin) account=$(psql -d "$sandbox" -At -c "select \"Id\" from pertime.accounts where \"Mobile\"='+989000000006'");auth_role=admin;;
    foreign_provider) account=$(psql -d "$sandbox" -At -c "select \"Id\" from pertime.accounts where \"Mobile\"='+989000000002'");auth_role=provider;;
  esac
  [[ "$account" =~ ^[a-zA-Z0-9-]+$ ]]
  token=$(python3 -c 'import secrets;print(secrets.token_urlsafe(32))')
  digest=$(printf %s "$token" | sha256sum | cut -d' ' -f1 | tr a-f A-F)
  id=$(python3 -c 'import uuid;print(uuid.uuid4())')
  psql -d "$sandbox" -v ON_ERROR_STOP=1 -c "insert into pertime.account_sessions (\"Id\",\"AccountId\",\"Role\",\"TokenDigest\",\"IssuedUtc\",\"ExpiresUtc\") values ('$id','$account','$auth_role','$digest',now(),now()+interval '1 hour')" >/dev/null
  export "PERTIME_TEST_${role^^}_TOKEN=$token"
done
ConnectionStrings__PerTime="$base;Database=$sandbox" ASPNETCORE_ENVIRONMENT=Staging Demo__Enabled=false Workspace__Enabled=false Kavenegar__OtpEnabled=false Kavenegar__ReminderEnabled=false Kavenegar__ReconciliationEnabled=false Payments__SandboxEnabled=true Web__Root="$repo/apps/web/dist/admin/browser" ASPNETCORE_URLS="$url" ASPNETCORE_Kestrel__Certificates__Default__Path="$scratch/cert.pfx" ASPNETCORE_Kestrel__Certificates__Default__Password="$pass" dotnet "$release_dir/PerTime.Api.dll" > "$scratch/host.log" 2>&1 & host_pid=$!
for attempt in {1..30}; do
  if curl -ksf "$url/health/ready" >/dev/null; then break; fi
  kill -0 "$host_pid" 2>/dev/null || exit 1
  sleep 1
done
curl -ksf "$url/health/ready" >/dev/null
python3 apps/backend/tests/payment-sandbox-browser.py --chromium "$PERTIME_CHROMIUM" --base "$url" --output "$out"
kill "$host_pid"; wait "$host_pid" 2>/dev/null || true; host_pid=
# Explicitly prove that the compiled production host refuses to enable the sandbox.
set +e
(ulimit -c 0; ASPNETCORE_ENVIRONMENT=Production Payments__SandboxEnabled=true dotnet "$release_dir/PerTime.Api.dll") > "$scratch/host.log" 2>&1
rc=$?
set -e
test "$rc" -ne 0
grep -q 'Sandbox payments cannot be enabled in Production' "$scratch/host.log"
echo "Production sandbox activation rejected."
# A database containing synthetic gateway rows is not production-ready even when the flag is off.
ConnectionStrings__PerTime="$base;Database=$sandbox" ASPNETCORE_ENVIRONMENT=Production Demo__Enabled=false Workspace__Enabled=false Kavenegar__OtpEnabled=false Kavenegar__ReminderEnabled=false Kavenegar__ReconciliationEnabled=false Payments__SandboxEnabled=false Web__Root="$repo/apps/web/dist/admin/browser" ASPNETCORE_URLS="$url" ASPNETCORE_Kestrel__Certificates__Default__Path="$scratch/cert.pfx" ASPNETCORE_Kestrel__Certificates__Default__Password="$pass" dotnet "$release_dir/PerTime.Api.dll" > "$scratch/host.log" 2>&1 & host_pid=$!
for attempt in {1..30}; do
  if curl -ksf "$url/health/live" >/dev/null; then break; fi
  kill -0 "$host_pid" 2>/dev/null || exit 1
  sleep 1
done
test "$(curl -ks -o /dev/null -w '%{http_code}' "$url/health/ready")" = 503
test "$(curl -ks -o /dev/null -w '%{http_code}' "$url/api/v1/identity/access-mode")" = 503
test "$(curl -ks -o /dev/null -w '%{http_code}' "$url/")" = 503
echo "Production readiness and application access rejected sandbox database."
kill "$host_pid"; wait "$host_pid" 2>/dev/null || true; host_pid=
# Fresh, migrated, synthetic acceptance DB: no access to the prior test or production data.
for migration in --migrate-identity --migrate-operations; do
  ConnectionStrings__PerTime="$base;Database=$acceptance" ASPNETCORE_ENVIRONMENT=Development DOTNET_ENVIRONMENT=Development dotnet "$release_dir/PerTime.Api.dll" "$migration"
done
ASPNETCORE_ENVIRONMENT=Staging DOTNET_ENVIRONMENT=Staging bash infrastructure/check-synthetic-data.sh "$acceptance"
export PERTIME_TEST_ADMIN_USERNAME="acceptance-admin-$tag"
export PERTIME_TEST_ADMIN_PASSWORD="$(openssl rand -hex 24)"
PERTIME_ACCEPTANCE_HTTPS_PORT="${url##*:}" Identity__OtpKey="$(openssl rand -base64 32)" Identity__SandboxAdminUsername="$PERTIME_TEST_ADMIN_USERNAME" Identity__SandboxAdminPassword="$PERTIME_TEST_ADMIN_PASSWORD" ASPNETCORE_Kestrel__Certificates__Default__Path="$scratch/cert.pfx" ASPNETCORE_Kestrel__Certificates__Default__Password="$pass" bash infrastructure/run-local-acceptance.sh "$release_dir/PerTime.Api.dll" "$repo/apps/web/dist/admin/browser" "$acceptance" > "$scratch/host.log" 2>&1 & host_pid=$!
for attempt in {1..30}; do
  if curl -ksf "$url/health/ready" >/dev/null; then break; fi
  kill -0 "$host_pid" 2>/dev/null || exit 1
  sleep 1
done
curl -ksf "$url/health/ready" >/dev/null
python3 apps/backend/tests/sandbox-auth-browser.py --chromium "$PERTIME_CHROMIUM" --base "$url"
# Test the real Angular dev-server proxy against this alternate HTTPS API port.
front_port=$(python3 -c 'import socket;s=socket.socket();s.bind(("127.0.0.1",0));print(s.getsockname()[1]);s.close()')
(cd apps/web; exec env PERTIME_API_TARGET="$url" node node_modules/@angular/cli/bin/ng.js serve admin --port "$front_port") > "$scratch/front.log" 2>&1 & front_pid=$!
for attempt in {1..180}; do
  if curl -ksf "https://localhost:$front_port/api/v1/identity/access-mode" >/dev/null; then break; fi
  kill -0 "$front_pid" 2>/dev/null || { tail -25 "$scratch/front.log"; exit 1; }
  sleep 1
done
direct_mode=$(curl -ksf "$url/api/v1/identity/access-mode")
proxy_mode=$(curl -ksf "https://localhost:$front_port/api/v1/identity/access-mode")
test "$direct_mode" = "$proxy_mode"
curl -ksf "https://localhost:$front_port/health/ready" >/dev/null
echo 'Separate Angular HTTPS dev server forwards identity and readiness to the selected backend port.'
python3 apps/backend/tests/booking-realtime-browser.py --chromium "$PERTIME_CHROMIUM" --base "https://localhost:$front_port"
kill "$front_pid"; wait "$front_pid" 2>/dev/null || true; front_pid=
unset PERTIME_TEST_ADMIN_USERNAME PERTIME_TEST_ADMIN_PASSWORD
kill "$host_pid"; wait "$host_pid" 2>/dev/null || true; host_pid=
bash infrastructure/package-release.sh "$release_dir" "$repo/apps/web/dist/admin/browser" "$out/release-package"
printf 'Full release regression passed. Synthetic screenshots and verified archive: %s\n' "$out"
