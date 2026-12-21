#!/usr/bin/env bash
# Test only, existing empty disposable database. Never changes schema.
set -euo pipefail
: "${PERTIME_READINESS_TEST_CONNECTION:?Set a disposable empty PostgreSQL connection.}"
repo=$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)
port=$(python3 -c 'import socket;s=socket.socket();s.bind(("127.0.0.1",0));print(s.getsockname()[1]);s.close()')
url="http://127.0.0.1:$port"
log=$(mktemp)
cleanup(){ if [[ -n ${pid:-} ]]; then kill "$pid" 2>/dev/null||true; wait "$pid" 2>/dev/null||true; fi; rm -f "$log"; }
trap cleanup EXIT
ASPNETCORE_ENVIRONMENT=Production ASPNETCORE_URLS="$url" Workspace__Enabled=false Demo__Enabled=false Kavenegar__OtpEnabled=false Kavenegar__ReminderEnabled=false Kavenegar__ReconciliationEnabled=false ConnectionStrings__PerTime="$PERTIME_READINESS_TEST_CONNECTION" dotnet "${PERTIME_READINESS_API_DLL:-$repo/apps/backend/src/Hosts/PerTime.Api/bin/Debug/net10.0/PerTime.Api.dll}" > "$log" 2>&1 & pid=$!
for i in {1..30}; do
  if curl -fsS "$url/health/live" >/dev/null 2>&1; then break; fi
  kill -0 "$pid" 2>/dev/null || exit 1
  sleep 1
done
test "$(curl -fsS "$url/health/live")" = Healthy
test "$(curl -s -o /dev/null -w '%{http_code}' "$url/health/ready")" = 503
echo "Production liveness healthy, unmigrated schema correctly not ready."
