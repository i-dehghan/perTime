#!/usr/bin/env bash
# Isolated synthetic TLS/API edge check. Builds local images only; no registry
# publication, real OTP provider, external API or production deployment.
set -euo pipefail
scratch=$(mktemp -d)
suffix=$(openssl rand -hex 4)
network="pertime-panel-check-$suffix"
upstream="$network-upstream"
cleanup(){
  local status=$?
  # Only synthetic fixtures; preserve useful startup/TLS diagnostics before
  # removing containers, including failures before any request can be sent.
  if (( status != 0 )); then
    for name in "$upstream" "$network-customer" "$network-provider" "$network-admin" "$network-invalid-tls"; do
      if docker inspect "$name" >/dev/null 2>&1; then
        echo "--- $name ---" >&2
        docker inspect --format 'state={{.State.Status}} exit={{.State.ExitCode}} error={{.State.Error}}' "$name" >&2 || true
        docker logs --tail 100 "$name" >&2 || true
      fi
    done
  fi
  for name in "$upstream" "$network-customer" "$network-provider" "$network-admin" "$network-invalid-tls"; do
    docker rm -f "$name" >/dev/null 2>&1 || true
  done
  docker network rm "$network" >/dev/null 2>&1 || true
  rm -f "$scratch"/{api.key,api.crt,web.crt,web.key,upstream.mjs,cookies.txt}
  rmdir "$scratch"
  return "$status"
}
trap cleanup EXIT
# Synthetic one-day certs; only this ephemeral isolated fixture trusts them.
openssl req -x509 -newkey rsa:2048 -nodes -days 1 -subj '/CN=upstream' \
    -addext 'subjectAltName=DNS:upstream' -keyout "$scratch/api.key" -out "$scratch/api.crt" >/dev/null 2>&1
openssl req -x509 -newkey rsa:2048 -nodes -days 1 -subj '/CN=localhost' \
    -addext 'subjectAltName=DNS:localhost,IP:127.0.0.1,IP:127.0.0.2,IP:127.0.0.3' \
    -keyout "$scratch/web.key" -out "$scratch/web.crt" >/dev/null 2>&1
# Readable only within this ephemeral scratch directory (mounted read-only)
# because the web edge must run as non-root. No real credentials/certificates.
chmod 755 "$scratch"
chmod 644 "$scratch"/{api.key,api.crt,web.key,web.crt}
cat > "$scratch/upstream.mjs" <<'JS'
import https from 'node:https';
import { readFileSync } from 'node:fs';
import { createHash } from 'node:crypto';
const keys={key:readFileSync('/fixture/api.key'),cert:readFileSync('/fixture/api.crt')};
const server=https.createServer(keys,(req,res)=>{
  const panel=req.headers['x-pertime-panel'];

  if(req.url?.startsWith('/api/v1/status')){res.setHeader('content-type','application/json');res.end(JSON.stringify({ready:true,localAcceptance:true}));return;}
  if(req.url?.startsWith('/api/v1/identity/access-mode')){res.setHeader('content-type','application/json');res.end(JSON.stringify({testAuthentication:false,adminPasswordEnabled:false,independentSessions:true}));return;}
  // Distinguish anonymous browser route guard from this synthetic header check.
  if(req.url==='/api/v1/identity/me'){res.statusCode=401;res.end();return;}
  if(req.url?.includes('seed=1'))res.setHeader('Set-Cookie','pertime_'+panel+'=synthetic-fixture; Path=/; Secure; HttpOnly; SameSite=Strict');
  res.setHeader('Content-Type','application/json');
  res.end(JSON.stringify({panel,host:req.headers.host,origin:req.headers.origin??'',cookie:req.headers.cookie??'',forwarded:req.headers['x-forwarded-for']??'',spoofed:req.headers.forwarded??''}));
});
server.on('upgrade',(req,socket)=>{
  const key=req.headers['sec-websocket-key'];
  if(typeof key!=='string'||req.url!=='/realtime/'+req.headers['x-pertime-panel']){
    socket.end('HTTP/1.1 403 Forbidden\r\n\r\n');return;
  }
  const accept=createHash('sha1').update(key+'258EAFA5-E914-47DA-95CA-C5AB0DC85B11').digest('base64');
  socket.write('HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: '+accept+'\r\n\r\n');
  socket.end();
});
server.listen(8443,'0.0.0.0');
JS
docker network create "$network" >/dev/null
docker run -d --name "$upstream" --network "$network" --network-alias upstream -v "$scratch:/fixture:ro" \
    node:24.22.3-bookworm-slim node /fixture/upstream.mjs >/dev/null
# Independently build each artifact and bind it to a distinct loopback IP,
# all at the same port. Deliberately do not use port-only cookie isolation.
for role in customer provider admin; do
  docker build --file infrastructure/Dockerfile.laravel-panels --build-arg "PERTIME_PANEL=$role" --tag "pertime-panel-$role:$suffix" .
done
run_panel(){
  local name=$1 role=$2 host=$3 port=$4 tls_name=$5
  docker run -d --name "$name" --network "$network" --read-only --tmpfs /tmp:mode=1777,nosuid,nodev -p "$host:$port:8443" \
      -e "PERTIME_PUBLIC_HOST=$host:$port" -e PERTIME_API_UPSTREAM=upstream:8443 \
      -e "PERTIME_API_TLS_NAME=$tls_name" -e PERTIME_REALTIME_UPSTREAM=upstream:8443 -e PERTIME_REALTIME_TLS_NAME=upstream \
      -v "$scratch/web.crt:/run/pertime/web.crt:ro" -v "$scratch/web.key:/run/pertime/web.key:ro" \
      -v "$scratch/api.crt:/run/pertime/api-ca.crt:ro" -v "$scratch/api.crt:/run/pertime/realtime-ca.crt:ro" "pertime-panel-$role:$suffix" >/dev/null
}
run_panel "$network-customer" customer 127.0.0.1 18443 upstream
run_panel "$network-provider" provider 127.0.0.2 18443 upstream
run_panel "$network-admin" admin 127.0.0.3 18443 upstream
curl_web(){ curl --noproxy '*' --cacert "$scratch/web.crt" --connect-timeout 2 --max-time 5 -sS "$@"; }
await_panel(){
  local name=$1 url=$2
  for i in {1..30}; do
    if curl_web -f "$url" >/dev/null 2>&1; then return 0; fi
    if [[ $(docker inspect --format '{{.State.Running}}' "$name") != true ]]; then
      echo "Panel stopped before TLS readiness: $name" >&2
      return 1
    fi
    sleep 1
  done
  echo "Timed out waiting for TLS readiness: $name ($url)" >&2
  curl_web -f "$url" >/dev/null || true
  return 1
}
await_panel "$network-customer" 'https://127.0.0.1:18443/api/v1/status'
await_panel "$network-provider" 'https://127.0.0.2:18443/api/v1/status'
await_panel "$network-admin" 'https://127.0.0.3:18443/api/v1/status'
# Python standard library: actual TLS / host / proxy checks, no live backend.
# curl cookie jar is shared by all three network origins.
export PERTIME_EDGE_TEST_CA="$scratch/web.crt"
export PERTIME_EDGE_TEST_JAR="$scratch/cookies.txt"
python infrastructure/laravel-panels/check-three-edges.py
for role in customer provider admin; do
  test "$(docker exec "$network-$role" id -u)" != 0
done
# Wrong upstream certificate name must fail closed even with correct CA.
run_panel "$network-invalid-tls" customer 127.0.0.1 18444 wrong.internal
await_panel "$network-invalid-tls" https://127.0.0.1:18444/
test "$(curl_web -o /dev/null -w '%{http_code}' https://127.0.0.1:18444/api/v1/status)" = 502
echo 'Three independent non-root HTTPS panel gateways: role allowlists, origin, host-only cookies, TLS and WebSocket upgrade passed.'
