#!/usr/bin/env bash
set -euo pipefail

repo_root=$(cd "$(dirname "${BASH_SOURCE[0]}")/../../.." && pwd)
scratch=$(mktemp -d)
project="pertime-integration-$(openssl rand -hex 6)"
export PERTIME_POSTGRES_PASSWORD
PERTIME_POSTGRES_PASSWORD=$(openssl rand -hex 24)
export PERTIME_POSTGRES_PORT=0
export ASPNETCORE_ENVIRONMENT=Development
export ASPNETCORE_URLS=http://127.0.0.1:0

compose=(docker compose --project-name "$project" -f "$repo_root/infrastructure/compose.yaml")
cleanup() {
  result=$?
  trap - EXIT
  if [[ -n ${api_pid:-} ]]; then
    kill "$api_pid" 2>/dev/null || true
    wait "$api_pid" 2>/dev/null || true
  fi
  "${compose[@]}" down --volumes || result=1
  rm -rf "$scratch"
  exit "$result"
}
trap cleanup EXIT

"${compose[@]}" up -d --wait --wait-timeout 60 postgres
database_address=$("${compose[@]}" port postgres 5432)
export ConnectionStrings__PerTime="Host=127.0.0.1;Port=${database_address##*:};Database=pertime;Username=pertime;Password=$PERTIME_POSTGRES_PASSWORD"

dotnet "$repo_root/apps/backend/tests/PerTime.Identity.Checks/bin/Debug/net10.0/PerTime.Identity.Checks.dll" --postgres

dotnet "$repo_root/apps/backend/src/Hosts/PerTime.Api/bin/Debug/net10.0/PerTime.Api.dll" > "$scratch/api.log" 2>&1 &
api_pid=$!
for attempt in {1..30}; do
  PERTIME_TEST_URL=$(sed -nE 's|.*(http://127\.0\.0\.1:[0-9]+).*|\1|p' "$scratch/api.log" | head -n 1)
  if [[ -n "$PERTIME_TEST_URL" ]]; then
    break
  fi
  kill -0 "$api_pid" 2>/dev/null || break
  sleep 1
done
: "${PERTIME_TEST_URL:?The API did not open a loopback listener}"
export PERTIME_TEST_URL

PERTIME_EXPECTED_READINESS=200 bash "$repo_root/apps/backend/tests/smoke.sh"
"${compose[@]}" stop postgres
PERTIME_EXPECTED_READINESS=503 bash "$repo_root/apps/backend/tests/smoke.sh"
echo "API smoke checks passed with and without PostgreSQL."
