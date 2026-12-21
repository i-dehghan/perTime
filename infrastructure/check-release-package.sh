#!/usr/bin/env bash
# Validate the actual application publish directory (not source-only assertions).
set -euo pipefail
dir=${1:?Supply the PerTime API release publish directory.}
python3 - "$dir" <<'PY'
import json,pathlib,sys
out=pathlib.Path(sys.argv[1])
deps=json.loads((out/"PerTime.Api.deps.json").read_text())["libraries"]
assert not any("sqlite" in name.lower() for name in deps), "SQLite found in release dependency graph"
assert not (out/"appsettings.Development.json").exists(), "Local configuration found in release package"
assert not any("sqlite" in x.name.lower() for x in out.rglob("*") if x.is_file()), "Native or managed SQLite library found"
print("Release publish excludes SQLite dependency and local development configuration.")
PY
# Even in Development mode the release binary cannot enable a local workspace.
log=$(mktemp)
trap 'rm -f "$log"' EXIT
set +e
(ulimit -c 0; ASPNETCORE_ENVIRONMENT=Development Demo__Enabled=true dotnet "$dir/PerTime.Api.dll") > "$log" 2>&1
rc=$?
set -e
test "$rc" -ne 0
grep -q 'does not include the local workspace' "$log"
echo "Local workspace activation rejected by compiled release package."
