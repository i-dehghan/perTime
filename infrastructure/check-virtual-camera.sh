#!/usr/bin/env bash
# Real QR camera regression against an isolated, disposable SQLite host.
set -euo pipefail
api=$(realpath "${1:?Pass built Debug API DLL}")
web=$(realpath "${2:?Pass built Angular directory}")
: "${PERTIME_CHROMIUM:?Set path to a Chromium executable.}"
scratch=$(mktemp -d)
chmod 700 "$scratch"
mkdir "$scratch/content"
host_pid=
cleanup() {
  result=$?
  trap - EXIT
  if [[ -n "$host_pid" ]]; then kill "$host_pid" 2>/dev/null || true; wait "$host_pid" 2>/dev/null || true; fi
  # Only private, temporary TLS credentials and browser output are removed.
  rm -f "$scratch/key.pem" "$scratch/cert.pem" "$scratch/cert.pfx" "$scratch/host.log"
  exit "$result"
}
trap cleanup EXIT
pass=$(openssl rand -hex 16)
openssl req -x509 -newkey rsa:2048 -nodes -days 1 -subj '/CN=localhost' -keyout "$scratch/key.pem" -out "$scratch/cert.pem" >/dev/null 2>&1
openssl pkcs12 -export -out "$scratch/cert.pfx" -inkey "$scratch/key.pem" -in "$scratch/cert.pem" -passout "pass:$pass"
port=$(python3 -c 'import socket;s=socket.socket();s.bind(("127.0.0.1",0));print(s.getsockname()[1]);s.close()')
url="https://127.0.0.1:$port"
ASPNETCORE_ENVIRONMENT=Development DOTNET_ENVIRONMENT=Development ASPNETCORE_CONTENTROOT="$scratch/content" LocalAcceptance__Enabled=true LocalAcceptance__TestOtpEnabled=true LocalAcceptance__Provider=SQLite LocalAcceptance__ExpandedFixtures=false LocalAcceptance__StateDirectory="$scratch/sqlite" Demo__Enabled=false Workspace__Enabled=false Kavenegar__OtpEnabled=false Kavenegar__ReminderEnabled=false Kavenegar__ReconciliationEnabled=false ASPNETCORE_URLS="$url" Preview__WebRoot="$web" ASPNETCORE_Kestrel__Certificates__Default__Path="$scratch/cert.pfx" ASPNETCORE_Kestrel__Certificates__Default__Password="$pass" dotnet "$api" > "$scratch/host.log" 2>&1 & host_pid=$!
for i in {1..60}; do
  if curl -ksf "$url/health/ready" >/dev/null; then break; fi
  kill -0 "$host_pid" 2>/dev/null || { tail -15 "$scratch/host.log"; exit 1; }
  sleep 1
done
curl -ksf "$url/health/ready" >/dev/null
grep -q 'SQLite local acceptance ready' "$scratch/host.log"
test "$(curl -ksf "$url/api/v1/identity/access-mode")" = '{"testAuthentication":true,"adminPasswordEnabled":true,"independentSessions":true}'
python3 "$(dirname "$0")/../apps/backend/tests/virtual-camera-qr-browser.py" --base "$url" --chromium "$PERTIME_CHROMIUM"
# The same isolated host exercises customer/provider inbox UX. The admin
# navigation is independently exercised by the native PostgreSQL browser,
# so a private development administrator password is not required in CI.
python3 "$(dirname "$0")/../apps/web/tests/stage63-ui-browser.py" --base "$url" --chromium "$PERTIME_CHROMIUM" --output "${PERTIME_TEST_ARTIFACTS:-$scratch}/stage63-inbox" --skip-admin
