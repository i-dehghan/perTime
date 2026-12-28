#!/usr/bin/env bash
# The owner's temporary SQLite acceptance path uses no external database.
set -euo pipefail
api=$(realpath "${1:?Pass built Debug API DLL}")
web=$(realpath "${2:?Pass built Angular directory}")
scratch=$(mktemp -d)
chmod 700 "$scratch"
mkdir "$scratch/content"
host_pid=
front_pid=
cleanup() {
  result=$?
  trap - EXIT
  if [[ -n "$front_pid" ]]; then kill "$front_pid" 2>/dev/null || true; wait "$front_pid" 2>/dev/null || true; fi
  if [[ -n "$host_pid" ]]; then kill "$host_pid" 2>/dev/null || true; wait "$host_pid" 2>/dev/null || true; fi
  # Only generated TLS/cookie/log files are removed. SQLite test data remains.
  rm -f "$scratch/key.pem" "$scratch/cert.pem" "$scratch/cert.pfx" "$scratch/host.log" "$scratch/front.log" "$scratch/cookies"
  exit "$result"
}
trap cleanup EXIT
pass=$(openssl rand -hex 16)
openssl req -x509 -newkey rsa:2048 -nodes -days 1 -subj '/CN=localhost' -keyout "$scratch/key.pem" -out "$scratch/cert.pem" >/dev/null 2>&1
openssl pkcs12 -export -out "$scratch/cert.pfx" -inkey "$scratch/key.pem" -in "$scratch/cert.pem" -passout "pass:$pass"
port=$(python3 -c 'import socket;s=socket.socket();s.bind(("127.0.0.1",0));print(s.getsockname()[1]);s.close()')
url="https://127.0.0.1:$port"
# The legacy baseline tests require exact old fixture IDs/counts. Test the actual
# default expanded data by restarting the same upgraded database at the end.
export LocalAcceptance__ExpandedFixtures=false
start(){
  ASPNETCORE_ENVIRONMENT=Development DOTNET_ENVIRONMENT=Development ASPNETCORE_CONTENTROOT="$scratch/content" LocalAcceptance__Enabled=true LocalAcceptance__TestOtpEnabled=true LocalAcceptance__Provider=SQLite LocalAcceptance__StateDirectory="$scratch/sqlite" Demo__Enabled=false Workspace__Enabled=false Kavenegar__OtpEnabled=false Kavenegar__ReminderEnabled=false Kavenegar__ReconciliationEnabled=false ASPNETCORE_URLS="$url" Preview__WebRoot="$web" ASPNETCORE_Kestrel__Certificates__Default__Path="$scratch/cert.pfx" ASPNETCORE_Kestrel__Certificates__Default__Password="$pass" dotnet "$api" > "$scratch/host.log" 2>&1 & host_pid=$!
  for i in {1..60}; do
    if curl -ksf "$url/health/ready" >/dev/null; then break; fi
    kill -0 "$host_pid" 2>/dev/null || { tail -15 "$scratch/host.log"; exit 1; }
    sleep 1
  done
  curl -ksf "$url/health/ready" >/dev/null
}
login(){
  local mobile=$1 role=$2 challenge request
  challenge=$(curl -ksf -H 'Content-Type: application/json' -H 'X-PerTime-Identity: 1' -d "{\"mobile\":\"$mobile\",\"role\":\"$role\"}" "$url/api/v1/identity/otp/request")
  request=$(printf '%s' "$challenge" | python3 -c 'import json,sys; c=json.load(sys.stdin); assert len(c["testCode"])==4; print(json.dumps({"mobile":sys.argv[1],"role":sys.argv[2],"challengeId":c["challengeId"],"code":c["testCode"]}))' "$mobile" "$role")
  printf '%s' "$request" | curl -ksf -b "$scratch/cookies" -c "$scratch/cookies" -H 'Content-Type: application/json' -H 'X-PerTime-Identity: 1' -d @- "$url/api/v1/identity/otp/verify"
}
start
grep -q 'SQLite local acceptance ready' "$scratch/host.log"
test "$(curl -ksf "$url/api/v1/identity/access-mode")" = '{"testAuthentication":true,"adminPasswordEnabled":true,"independentSessions":true}'
test "$(curl -ks -o /dev/null -w '%{http_code}' -H 'Content-Type: application/json' -H 'X-PerTime-Workspace: 1' -d '{}' "$url/api/v1/workspace/login/provider")" = 404
# Immediate repeated issuance must not hit the local request rate limit or cooldown.
for i in {1..20}; do
  curl -ksf -H 'Content-Type: application/json' -H 'X-PerTime-Identity: 1' -d '{"mobile":"09000001001","role":"customer"}' "$url/api/v1/identity/otp/request" | python3 -c 'import json,sys; assert json.load(sys.stdin)["resendSeconds"]==0'
done
# A challenge requested for a customer must not authorize the provider role.
challenge=$(curl -ksf -H 'Content-Type: application/json' -H 'X-PerTime-Identity: 1' -d '{"mobile":"09000001001","role":"customer"}' "$url/api/v1/identity/otp/request")
request=$(printf '%s' "$challenge" | python3 -c 'import json,sys; c=json.load(sys.stdin); print(json.dumps({"mobile":"09000001001","role":"provider","challengeId":c["challengeId"],"code":c["testCode"]}))')
test "$(printf '%s' "$request" | curl -ks -o /dev/null -w '%{http_code}' -H 'Content-Type: application/json' -H 'X-PerTime-Identity: 1' -d @- "$url/api/v1/identity/otp/verify")" = 401
login 09000001001 customer >/dev/null
curl -ksf -b "$scratch/cookies" -H "X-PerTime-Panel: customer" "$url/api/v1/workspace/customer/businesses" | python3 -c 'import json,sys; r=json.load(sys.stdin); assert len(r["businesses"])==6 and len(r["visits"])==12'
login 09000002001 provider >/dev/null
curl -ksf -b "$scratch/cookies" -H "X-PerTime-Panel: provider" "$url/api/v1/workspace/businesses" | python3 -c 'import json,sys; assert len(json.load(sys.stdin))==1'
# Both role cookies exist in the same client. No ambiguous role or privilege escalation.
test "$(curl -ks -b "$scratch/cookies" -o /dev/null -w '%{http_code}' "$url/api/v1/identity/me")" = 401
test "$(curl -ks -b "$scratch/cookies" -H 'X-PerTime-Panel: admin' -o /dev/null -w '%{http_code}' "$url/api/v1/identity/me")" = 401
curl -ksf -b "$scratch/cookies" -H 'X-PerTime-Panel: customer' "$url/api/v1/identity/me" | python3 -c 'import json,sys; assert json.load(sys.stdin)["role"]=="customer"'
curl -ksf -b "$scratch/cookies" -H 'X-PerTime-Panel: provider' "$url/api/v1/identity/me" | python3 -c 'import json,sys; assert json.load(sys.stdin)["role"]=="provider"'
login 09000001988 customer >/dev/null
curl -ksf -b "$scratch/cookies" -H "X-PerTime-Panel: customer" "$url/api/v1/workspace/customer/businesses" | python3 -c 'import json,sys; r=json.load(sys.stdin); assert not r["businesses"] and not r["visits"]'
test "$(curl -ks -o /dev/null -w '%{http_code}' -H 'Content-Type: application/json' -H 'X-PerTime-Identity: 1' -d '{"username":"iman","password":"not-the-configured-password"}' "$url/api/v1/identity/admin/login")" = 401
curl -ksf -b "$scratch/cookies" -c "$scratch/cookies" -H 'X-PerTime-Identity: 1' -H 'X-PerTime-Panel: customer' -H 'Content-Type: application/json' -d '{}' "$url/api/v1/identity/logout" >/dev/null
test "$(curl -ks -b "$scratch/cookies" -H 'X-PerTime-Panel: customer' -o /dev/null -w '%{http_code}' "$url/api/v1/identity/me")" = 401
curl -ksf -b "$scratch/cookies" -H 'X-PerTime-Panel: provider' "$url/api/v1/identity/me" | python3 -c 'import json,sys; assert json.load(sys.stdin)["role"]=="provider"'
kill "$host_pid"; wait "$host_pid" 2>/dev/null || true; host_pid=
start
python3 - "$scratch/sqlite/pertime.db" <<'PY'
import sqlite3,sys
c=sqlite3.connect(sys.argv[1])
for table,count in [('LocalAcceptanceAccounts',12),('DemoBusinesses',6),('DemoServices',12),('DemoClientVisits',24),('DemoBookings',12),('LocalGrantedClients',12)]:
    assert c.execute('SELECT count(*) FROM '+table).fetchone()[0]==count,table
PY
echo "SQLite API: 20 immediate OTP requests, role-bound challenge, independent role cookies, scoped logout, account data and persistence checks passed."
# Fixture for an existing ungranted client from a previous local version.
# The granted relationship must reuse this row and not replace its saved label.
python3 - "$scratch/sqlite/pertime.db" <<'PYEXISTING'
import sqlite3,sys
c=sqlite3.connect(sys.argv[1])
business=c.execute("SELECT Id FROM DemoBusinesses ORDER BY Id LIMIT 1").fetchone()[0]
row=c.execute("INSERT INTO DemoClients(BusinessId,Name) VALUES(?,?)",(business,"Existing local client")).lastrowid
c.execute("INSERT INTO DemoClientMobiles(ClientId,BusinessId,Mobile) VALUES(?,?,?)",(row,business,"09000001977"))
c.commit()
PYEXISTING
python3 "$(dirname "$0")/../apps/backend/tests/sqlite-consent-api.py" "$url" --expect-existing
kill "$host_pid"; wait "$host_pid" 2>/dev/null || true; host_pid=
start
python3 "$(dirname "$0")/../apps/backend/tests/sqlite-consent-api.py" "$url" --verify-only
python3 "$(dirname "$0")/../apps/backend/tests/sqlite-photos-api.py" "$url"
python3 - "$scratch/sqlite/pertime.db" <<'PYTEST'
import sqlite3,sys
c=sqlite3.connect(sys.argv[1])
assert c.execute("SELECT COUNT(*) FROM DemoClientVisits WHERE Note='Synthetic consent history'").fetchone()[0]==1
# Both consent directions preserve history and the former customer record.
assert c.execute("SELECT COUNT(*) FROM LocalBusinessRelationships WHERE State='revoked' AND ClientId IS NOT NULL AND Direction='provider' AND Mobile='09000001977' AND CustomerActor IS NULL").fetchone()[0]==1
assert c.execute("SELECT COUNT(*) FROM LocalBusinessRelationships WHERE State='revoked' AND ClientId IS NOT NULL AND Direction='customer' AND Mobile='09000001974' AND CustomerActor IS NOT NULL").fetchone()[0]==1
assert c.execute("SELECT COUNT(*) FROM LocalBusinessRelationships WHERE State='revoked' AND ClientId IS NOT NULL").fetchone()[0]==2
assert c.execute("SELECT e.State FROM LocalMembershipEvents e JOIN LocalBusinessRelationships r ON r.Id=e.RelationshipId WHERE r.Mobile='09000001974' AND e.Direction='customer' ORDER BY e.Id").fetchall()==[('pending',),('granted',),('revoked',)]
assert c.execute("SELECT Name FROM DemoClients c JOIN DemoClientMobiles m ON m.ClientId=c.Id WHERE m.Mobile='09000001977'").fetchone()[0]=="Existing local client"
PYTEST
if [[ -n "${PERTIME_CHROMIUM:-}" && "${PERTIME_TEST_SCENARIO_BROWSER_ONLY:-0}" != 1 ]]; then
  args=(--sqlite --chromium "$PERTIME_CHROMIUM" --base "$url")
  if [[ -z "${PERTIME_TEST_ADMIN_USERNAME:-}" || -z "${PERTIME_TEST_ADMIN_PASSWORD:-}" ]]; then args+=(--skip-admin); fi
  if [[ "${PERTIME_TEST_DEV_PROXY_ONLY:-0}" != 1 ]]; then python3 "$(dirname "$0")/../apps/backend/tests/sandbox-auth-browser.py" "${args[@]}"; fi
  if [[ "${PERTIME_TEST_DEV_PROXY_ONLY:-0}" != 1 ]]; then python3 "$(dirname "$0")/../apps/backend/tests/booking-realtime-browser.py" --sqlite --chromium "$PERTIME_CHROMIUM" --base "$url"; fi
  if [[ "${PERTIME_TEST_SKIP_DEV_PROXY:-0}" != 1 ]]; then
  # Exercise the actual separate Angular HTTPS development-server entry point too.
  front_port=$(python3 -c 'import socket;s=socket.socket();s.bind(("127.0.0.1",0));print(s.getsockname()[1]);s.close()')
  repo=$(cd "$(dirname "$0")/.." && pwd)
  (cd "$repo/apps/web"; exec env PERTIME_API_TARGET="$url" node node_modules/@angular/cli/bin/ng.js serve admin --port "$front_port") >"$scratch/front.log" 2>&1 & front_pid=$!
  front_url="https://localhost:$front_port"
  for attempt in {1..180}; do
    if curl -ksf "$front_url/api/v1/identity/access-mode" >/dev/null; then break; fi
    kill -0 "$front_pid" 2>/dev/null || { tail -25 "$scratch/front.log"; exit 1; }
    sleep 1
  done
  curl -ksf "$front_url/api/v1/identity/access-mode" >/dev/null
  args=(--sqlite --chromium "$PERTIME_CHROMIUM" --base "$front_url")
  if [[ -z "${PERTIME_TEST_ADMIN_USERNAME:-}" || -z "${PERTIME_TEST_ADMIN_PASSWORD:-}" ]]; then args+=(--skip-admin); fi
  python3 "$repo/apps/backend/tests/sandbox-auth-browser.py" "${args[@]}"
  # The separate dev server has completed its own browser acceptance; release
  # its watchers/resources before the remaining direct-API browser scenarios.
  kill "$front_pid"; wait "$front_pid" 2>/dev/null || true; front_pid=
  fi
fi
# Import a private local scenario using only synthetic account values, on an existing database.
kill "$host_pid"; wait "$host_pid" 2>/dev/null || true; host_pid=
cat >"$scratch/content/pertime.local-scenario.json" <<'JSON'
{"customer":{"mobile":"09000003990","firstName":"ایمان","lastName":"آزمایشی"},"barber":{"mobile":"09000003991","firstName":"آرش","lastName":"آزمایشی"},"autoMaintenance":{"mobile":"09000003992","firstName":"مهدی","lastName":"آزمایشی"}}
JSON
start
python3 "$(dirname "$0")/../apps/backend/tests/sqlite-scenario-api.py" "$url"
kill "$host_pid"; wait "$host_pid" 2>/dev/null || true; host_pid=
start
python3 "$(dirname "$0")/../apps/backend/tests/sqlite-scenario-api.py" "$url" --verify-only
python3 "$(dirname "$0")/../apps/backend/tests/sqlite-check-in-api.py" "$url" "$scratch/sqlite/pertime.db"
if [[ -n "${PERTIME_CHROMIUM:-}" ]]; then
  python3 "$(dirname "$0")/../apps/backend/tests/sqlite-photos-browser.py" --base "$url" --chromium "$PERTIME_CHROMIUM"
  python3 "$(dirname "$0")/../apps/backend/tests/sqlite-navigation-browser.py" --base "$url" --chromium "$PERTIME_CHROMIUM"
  python3 "$(dirname "$0")/../apps/backend/tests/role-guide-browser.py" --base "$url" --chromium "$PERTIME_CHROMIUM"
  mobile_output="${PERTIME_TEST_ARTIFACTS:-$scratch}/figma-mobile"
  mkdir -p "$mobile_output"
  python3 "$(dirname "$0")/../apps/backend/tests/figma-mobile-browser.py" --base "$url" --chromium "$PERTIME_CHROMIUM" --output "$mobile_output"
  for width in 400 320; do
    for screen in customer-home customer-directory customer-booking provider-home provider-services provider-schedule; do
      test -s "$mobile_output/$screen-$width.png"
    done
  done
  python3 "$(dirname "$0")/../apps/backend/tests/sqlite-check-in-browser.py" --base "$url" --chromium "$PERTIME_CHROMIUM"
fi
python3 "$(dirname "$0")/../apps/backend/tests/sqlite-admin-business-api.py" "$url"
python3 "$(dirname "$0")/../apps/backend/tests/sqlite-provider-catalog-api.py" "$url"
if [[ -n "${PERTIME_CHROMIUM:-}" ]]; then
  python3 "$(dirname "$0")/../apps/backend/tests/sqlite-admin-business-browser.py" --base "$url" --chromium "$PERTIME_CHROMIUM"
  python3 "$(dirname "$0")/../apps/backend/tests/sqlite-provider-catalog-browser.py" --base "$url" --chromium "$PERTIME_CHROMIUM"
fi
python3 "$(dirname "$0")/../apps/backend/tests/sqlite-membership-qr-api.py" "$url" "$scratch/sqlite/pertime.db"
if [[ -n "${PERTIME_CHROMIUM:-}" ]]; then
  python3 "$(dirname "$0")/../apps/backend/tests/sqlite-membership-qr-browser.py" --base "$url" --chromium "$PERTIME_CHROMIUM"
fi
kill "$host_pid"; wait "$host_pid" 2>/dev/null || true; host_pid=
expanded_snapshot="$scratch/expanded-fixture-snapshot.json"
expanded_test="$(dirname "$0")/../apps/backend/tests/sqlite-expanded-fixtures.py"
python3 "$expanded_test" before "$scratch/sqlite/pertime.db" "$expanded_snapshot"
unset LocalAcceptance__ExpandedFixtures
start
python3 "$expanded_test" after "$scratch/sqlite/pertime.db" "$expanded_snapshot" "$url"
kill "$host_pid"; wait "$host_pid" 2>/dev/null || true; host_pid=
start
python3 "$expanded_test" restart "$scratch/sqlite/pertime.db" "$expanded_snapshot"
if [[ -n "${PERTIME_CHROMIUM:-}" ]]; then
  python3 "$(dirname "$0")/../apps/backend/tests/sqlite-expanded-browser.py" --base "$url" --chromium "$PERTIME_CHROMIUM" --output "${PERTIME_TEST_ARTIFACTS:-$scratch}/figma-mobile/customer-expanded-explore-390.png"
  # This scenario changes membership state, so run after all legacy fixture and
  # expanded snapshot/count assertions. The same real API/DB and role-isolated
  # browser sessions exercise automatic public-profile/Explore/inbox refresh.
  python3 "$(dirname "$0")/../apps/backend/tests/sqlite-public-membership-browser.py" --base "$url" --chromium "$PERTIME_CHROMIUM"
fi
echo 'SQLite default local acceptance: unique accounts, scoped seed, no legacy bypass, challenge, admin guard and persistence on restart passed.'
