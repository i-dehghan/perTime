#!/usr/bin/env bash
# Test-only: operator must explicitly supply the disposable local database created by the regression suite.
set -euo pipefail
: "${PERTIME_ALLOW_DISPOSABLE_DATABASES:?Set 1 for an isolated PostgreSQL server.}"
[[ "$PERTIME_ALLOW_DISPOSABLE_DATABASES" == 1 && "${PGHOST:-127.0.0.1}" == "127.0.0.1" ]] || exit 2
db=${1:?Supply empty synthetic database name}
dll=${2:?Supply release API DLL}
connection=${3:?Supply isolated database connection string}
[[ "$db" =~ ^pertime_test_empty_[a-z0-9]+$ ]]
[[ -f "$dll" ]]
# Migration is explicitly invoked on this disposable DB, never automatic.
ASPNETCORE_ENVIRONMENT=Development ConnectionStrings__PerTime="$connection" dotnet "$dll" --migrate-operations
psql -d "$db" -v ON_ERROR_STOP=1 -q <<'SQL'
INSERT INTO pertime.accounts ("Id","Mobile","DisplayName","CreatedUtc")
VALUES (gen_random_uuid(),'+989000000061','Synthetic verified owner',now()),(gen_random_uuid(),'+989000000062','Synthetic other account',now());
INSERT INTO pertime.account_roles ("AccountId","Role") SELECT "Id",'provider' FROM pertime.accounts;
SQL
log=$(mktemp); trap 'rm -f "$log"' EXIT
expect_denied(){
  set +e
  (ulimit -c 0; ASPNETCORE_ENVIRONMENT=Production ConnectionStrings__PerTime="$connection" Release__AllowInitialAdminBootstrap="$1" Release__InitialAdminMobile="$2" dotnet "$dll" --bootstrap-initial-admin) > "$log" 2>&1
  rc=$?
  set -e
  [[ "$rc" -ne 0 ]]
}
expected_count(){ test "$(psql -d "$db" -Atc "select count(*) from pertime.account_roles where \"Role\"='admin'")" = "$1"; }
expect_denied false 09000000061; expected_count 0
expect_denied true 09000000063; expected_count 0
ASPNETCORE_ENVIRONMENT=Production ConnectionStrings__PerTime="$connection" Release__AllowInitialAdminBootstrap=true Release__InitialAdminMobile=09000000061 dotnet "$dll" --bootstrap-initial-admin
ASPNETCORE_ENVIRONMENT=Production ConnectionStrings__PerTime="$connection" Release__AllowInitialAdminBootstrap=true Release__InitialAdminMobile=09000000061 dotnet "$dll" --bootstrap-initial-admin
expect_denied true 09000000062; expected_count 1
test "$(psql -d "$db" -Atc 'select count(*) from pertime.initial_admin_audit')" = 1
echo "Initial admin bootstrap: explicit operator opt-in, existing verified account, one audited grant, idempotency and second admin rejection passed."
