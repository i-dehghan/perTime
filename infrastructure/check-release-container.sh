#!/usr/bin/env bash
# Test-only release container configuration. No external gateway, no production deployment.
set -euo pipefail
scratch=$(mktemp -d)
container=pertime-release-check-$(openssl rand -hex 4)
cleanup(){
  docker rm -f "$container" >/dev/null 2>&1 || true
  rm -f "$scratch/key.pem" "$scratch/cert.pem" "$scratch/cert.pfx"
  rmdir "$scratch"
}
trap cleanup EXIT
export PERTIME_POSTGRES_PASSWORD=$(openssl rand -hex 24)
export PERTIME_CONNECTION_STRING="Host=postgres;Database=pertime;Username=pertime;Password=$PERTIME_POSTGRES_PASSWORD"
export PERTIME_OTP_KEY=$(openssl rand -base64 32)
export PERTIME_TLS_PASSWORD=$(openssl rand -hex 16)
export PERTIME_TLS_PFX="$scratch/cert.pfx"
openssl req -x509 -newkey rsa:2048 -nodes -days 1 -subj '/CN=localhost' -keyout "$scratch/key.pem" -out "$scratch/cert.pem" >/dev/null 2>&1
openssl pkcs12 -export -out "$PERTIME_TLS_PFX" -inkey "$scratch/key.pem" -in "$scratch/cert.pem" -passout "pass:$PERTIME_TLS_PASSWORD"
chmod 644 "$PERTIME_TLS_PFX"
docker compose -f infrastructure/compose.release.yaml config --quiet
# No database or live vendor configuration is passed into this isolated shell check.
export ASPNETCORE_Kestrel__Certificates__Default__Password="$PERTIME_TLS_PASSWORD"
docker run -d --name "$container" --publish 127.0.0.1::8443 \
    -e ASPNETCORE_Kestrel__Certificates__Default__Password \
    -e ASPNETCORE_Kestrel__Certificates__Default__Path=/run/pertime/tls.pfx \
    -v "$PERTIME_TLS_PFX":/run/pertime/tls.pfx:ro pertime:release-candidate
port=$(docker port "$container" 8443/tcp | sed 's/.*://')
base="https://127.0.0.1:$port"
for i in {1..30}; do
  if curl -ksf "$base/health/live" >/dev/null; then break; fi
  sleep 1
done
test "$(curl -ksf "$base/health/live")" = Healthy
curl -ksf "$base/" | grep -q '<pertime-admin'
curl -ksf "$base/ngsw.json" >/dev/null
test "$(curl -ks -o /dev/null -w '%{http_code}' "$base/swagger/index.html")" = 404
test "$(curl -ks -o /dev/null -w '%{http_code}' "$base/api/v1/identity/me")" = 401
test "$(docker exec "$container" id -u)" != 0
test "$(docker exec "$container" sh -c 'test -f /app/PerTime.Api.deps.json && echo present')" = present
if docker exec "$container" grep -Eiq 'SQLitePCLRaw|Microsoft.EntityFrameworkCore.Sqlite|Microsoft.Data.Sqlite' /app/PerTime.Api.deps.json; then
  echo "Release artifact unexpectedly contains SQLite."
  exit 1
fi
docker exec "$container" sh -c 'test ! -f /app/appsettings.Development.json'
echo "Release image production HTTPS shell and non-root container checks passed."
