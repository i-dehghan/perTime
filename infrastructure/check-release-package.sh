#!/usr/bin/env bash
# Validate the actual application publish directory (not source-only assertions).
set -euo pipefail
dir=${1:?Supply the PerTime API release publish directory.}
python3 - "$dir" <<'PY'
import json,pathlib,sys
out=pathlib.Path(sys.argv[1])
deps=json.loads((out/"PerTime.Api.deps.json").read_text())["libraries"]
assert not any("sqlite" in name.lower() or "pertime.localworkspace" in name.lower() for name in deps), "Local persistence found in release dependency graph"
assert not (out/"PerTime.LocalWorkspace.dll").exists(), "Local workspace assembly must not be published"
for assembly in ("PerTime.Identity.Domain", "PerTime.Operations.Domain", "PerTime.Presentation.Http", "PerTime.Hosting", "PerTime.NotificationAdapters", "PerTime.Push.Protocol"):
    assert (out/(assembly+".dll")).is_file(), f"Missing distinct architecture assembly: {assembly}"
for context in ("Accounts","Administration","Bookings","Businesses","Catalog","Commerce","Notifications","Relationships","Support","Visits"):
    for layer in ("Domain","Application"):
        assembly=f"PerTime.Operations.{context}.{layer}.dll"
        assert (out/assembly).is_file(), f"Missing independently compiled context: {assembly}"
assert (out/"PerTime.Operations.SharedKernel.dll").is_file()
assert not (out/"appsettings.Development.json").exists(), "Local configuration found in release package"
assert not (out/"appsettings.Local.json").exists(), "Private local configuration found in release package"
assert not any("sqlite" in x.name.lower() for x in out.rglob("*") if x.is_file()), "Native or managed SQLite library found"
assert (out/"licenses/SkiaSharp-LICENSE.txt").is_file() and (out/"licenses/SkiaSharp-THIRD-PARTY-NOTICES.txt").is_file(), "Missing upstream licenses"
assert any(out.rglob("libSkiaSharp.so")), "Missing Linux image decoder"
assert not any(out.rglob("libSkiaSharp.pdb")), "Unnecessary native debug symbols"
print("Release publish excludes SQLite dependency and local development configuration; image codec and notices present.")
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

set +e
(ulimit -c 0; ASPNETCORE_ENVIRONMENT=Development LocalAcceptance__Enabled=true dotnet "$dir/PerTime.Api.dll") > "$log" 2>&1
rc=$?
set -e
test "$rc" -ne 0
grep -q 'Automatic local acceptance is not included in the release package' "$log"
echo "Automatic local acceptance activation rejected by compiled release package."
