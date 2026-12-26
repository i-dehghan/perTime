#!/usr/bin/env bash
# Verify one-click source-development startup, including the actual Docker fallback
# in hosted CI. All generated OTPs and local credentials remain in private process state.
set -euo pipefail
api=$(realpath "${1:?Pass built Debug API DLL}")
web=$(realpath "${2:?Pass built web directory}")
[[ "${PERTIME_ALLOW_DISPOSABLE_DATABASES:-}" == 1 ]]
scratch=$(mktemp -d)
chmod 700 "$scratch"
host_pid=
cleanup() {
  result=$?
  trap - EXIT
  if [[ -n "$host_pid" ]]; then kill "$host_pid" 2>/dev/null || true; wait "$host_pid" 2>/dev/null || true; fi
  if [[ "${PERTIME_TEST_AUTO_DOCKER:-}" == 1 && -f "$scratch/state/local-v1.json" ]]; then
    id=$(python3 -c 'import json,sys; print(json.load(open(sys.argv[1]))["Id"])' "$scratch/state/local-v1.json")
    if [[ "$id" =~ ^[a-f0-9]{16}$ ]] && [[ $(docker container inspect --format '{{index .Config.Labels "io.pertime.acceptance"}}' "pertime-acceptance-$id" 2>/dev/null || true) == "$id" ]]; then
      docker stop "pertime-acceptance-$id" >/dev/null 2>&1 || true
    fi
  fi
  # Only temporary test credentials and logs; the disposable database/container volume is retained.
  rm -f "$scratch/key.pem" "$scratch/cert.pem" "$scratch/cert.pfx" "$scratch/host.log" "$scratch/cookies" "$scratch/state/local-v1.json"
  rmdir "$scratch/state" 2>/dev/null || true
  rmdir "$scratch"
  exit "$result"
}
trap cleanup EXIT
pass=$(openssl rand -hex 16)
openssl req -x509 -newkey rsa:2048 -nodes -days 1 -subj '/CN=localhost' -keyout "$scratch/key.pem" -out "$scratch/cert.pem" >/dev/null 2>&1
openssl pkcs12 -export -out "$scratch/cert.pfx" -inkey "$scratch/key.pem" -in "$scratch/cert.pem" -passout "pass:$pass"
port=$(python3 -c 'import socket;s=socket.socket();s.bind(("127.0.0.1",0));print(s.getsockname()[1]);s.close()')
url="https://127.0.0.1:$port"
(
  unset Identity__OtpKey Identity__SandboxAdminUsername Identity__SandboxAdminPassword Identity__SandboxAdminMobile Identity__SandboxEnabled
  export ASPNETCORE_ENVIRONMENT=Development DOTNET_ENVIRONMENT=Development LocalAcceptance__Enabled=true LocalAcceptance__TestOtpEnabled=true LocalAcceptance__StateDirectory="$scratch/state"
  export Demo__Enabled=false Workspace__Enabled=false Kavenegar__OtpEnabled=false Kavenegar__ReminderEnabled=false Kavenegar__ReconciliationEnabled=false
  export ASPNETCORE_URLS="$url" Web__Root="$web" ASPNETCORE_Kestrel__Certificates__Default__Path="$scratch/cert.pfx" ASPNETCORE_Kestrel__Certificates__Default__Password="$pass"
  if [[ "${PERTIME_TEST_AUTO_DOCKER:-}" == 1 ]]; then
    unset ConnectionStrings__PerTime
  else
    export ConnectionStrings__PerTime="${PERTIME_AUTO_NATIVE_CONNECTION:?Set dedicated loopback PostgreSQL test connection}"
  fi
  exec dotnet "$api"
) > "$scratch/host.log" 2>&1 & host_pid=$!
for i in {1..180}; do
  if curl -ksf "$url/health/ready" >/dev/null; then break; fi
  kill -0 "$host_pid" 2>/dev/null || { echo 'Automatic local acceptance host failed to start.' >&2; exit 1; }
  sleep 1
done
curl -ksf "$url/health/ready" >/dev/null
mode=$(curl -ksf "$url/api/v1/identity/access-mode")
printf '%s' "$mode" | python3 -c 'import json,sys; assert json.load(sys.stdin)=={"testAuthentication":True,"adminPasswordEnabled":True,"independentSessions":True}, "Unexpected automatic access capabilities"'
# Use the actual protected challenge without displaying its synthetic OTP.
challenge=$(curl -ksf -H 'Content-Type: application/json' -H 'X-PerTime-Identity: 1' -d '{"mobile":"09000001001"}' "$url/api/v1/identity/otp/request")
request=$(printf '%s' "$challenge" | python3 -c 'import json,sys; c=json.load(sys.stdin); assert len(c["testCode"])==4; print(json.dumps({"mobile":"09000001001","role":"customer","challengeId":c["challengeId"],"code":c["testCode"]}))')
printf '%s' "$request" | curl -ksf -c "$scratch/cookies" -H 'Content-Type: application/json' -H 'X-PerTime-Identity: 1' -d @- "$url/api/v1/identity/otp/verify" >/dev/null
curl -ksf -b "$scratch/cookies" "$url/api/v1/operations/customer/businesses" | python3 -c 'import json,sys; assert len(json.load(sys.stdin))==6'
test "$(curl -ks -o /dev/null -w '%{http_code}' -H 'Content-Type: application/json' -H 'X-PerTime-Identity: 1' -d '{"username":"iman","password":"not-the-configured-password"}' "$url/api/v1/identity/admin/login")" = 401
echo 'Automatic Development configuration, migrated/seeded isolated PostgreSQL, six customer businesses, OTP and admin availability passed without manual identity settings.'
