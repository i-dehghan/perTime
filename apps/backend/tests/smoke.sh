#!/usr/bin/env bash
set -euo pipefail

: "${PERTIME_TEST_URL:?Set the URL of a running development API}"
: "${PERTIME_EXPECTED_READINESS:=503}"
base_url="${PERTIME_TEST_URL%/}"
scratch=$(mktemp -d)
trap 'rm -rf "$scratch"' EXIT

test "$(curl -fsS "$base_url/health/live")" = Healthy
test "$(curl -sS -o /dev/null -w '%{http_code}' "$base_url/health/ready")" = "$PERTIME_EXPECTED_READINESS"
test "$(curl -sS -H 'Accept: application/problem+json' -o "$scratch/problem.json" -w '%{http_code}' "$base_url/missing")" = 404
curl -fsS "$base_url/swagger/index.html" > "$scratch/swagger.html"
curl -fsS "$base_url/openapi/v1.json" > "$scratch/openapi.json"
curl -fsS -D "$scratch/status.headers" "$base_url/api/v1/status" > "$scratch/status.json"
check_mobile_format() {
  local expected_status=$1 payload=$2
  test "$(curl -sS -H 'Content-Type: application/json' --data "$payload" \
    -o "$scratch/mobile.json" -w '%{http_code}' "$base_url/api/v1/identity/mobile-format")" = "$expected_status"
}

check_mobile_format 204 '{"mobile":"09120000000"}'
check_mobile_format 204 '{"mobile":"+۹۸ ۹۱۲-۰۰۰۰۰۰۰"}'
check_mobile_format 204 '{"mobile":"٠٠٩٨٩١٢٠٠٠٠٠٠٠"}'
check_mobile_format 400 '{"mobile":"02100000000"}'
check_mobile_format 400 '{"mobile":"09400000000"}'
check_mobile_format 400 '{"mobile":"+9809120000000"}'
check_mobile_format 400 '{"mobile":"09120000000x"}'
check_mobile_format 400 '{"mobile":null}'
python3 - "$scratch" "$PERTIME_EXPECTED_READINESS" <<'PY'
import json
from pathlib import Path
import sys

directory = Path(sys.argv[1])
problem = json.loads((directory / 'problem.json').read_text())
contract = json.loads((directory / 'openapi.json').read_text())
assert problem['status'] == 404
assert contract['openapi'].startswith('3.')
assert 'swagger-ui-bundle.js' in (directory / 'swagger.html').read_text()
assert '/api/v1/status' in contract['paths']
assert '/api/v1/identity/mobile-format' in contract['paths']
assert 'mobile' in json.loads((directory / 'mobile.json').read_text())['errors']
status = json.loads((directory / 'status.json').read_text())
assert status == {'ready': sys.argv[2] == '200'}
assert 'cache-control: no-store' in (directory / 'status.headers').read_text().lower()
PY
