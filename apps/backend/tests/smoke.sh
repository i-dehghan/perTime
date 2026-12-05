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
curl -fsS "$base_url/openapi/v1.json" > "$scratch/openapi.json"
python3 - "$scratch" <<'PY'
import json
from pathlib import Path
import sys

directory = Path(sys.argv[1])
problem = json.loads((directory / 'problem.json').read_text())
contract = json.loads((directory / 'openapi.json').read_text())
assert problem['status'] == 404
assert contract['openapi'].startswith('3.')
PY
