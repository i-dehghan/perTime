#!/usr/bin/env bash
# Package the exact compiled API and Angular artifacts that passed verification.
set -euo pipefail
api=$(cd "${1:?Pass tested Release API publish directory}" && pwd)
web=$(cd "${2:?Pass tested Angular production browser directory}" && pwd)
destination=${3:?Pass output folder}
repo=$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)
version=$(cat "$repo/VERSION")
[[ "$version" =~ ^[0-9]+\.[0-9]+\.[0-9]+(-[a-zA-Z0-9.]+)?$ ]]
mkdir -p "$destination"
destination=$(cd "$destination" && pwd)
commit=$(git -C "$repo" rev-parse HEAD)
source_status=clean
if [[ -n $(git -C "$repo" status --porcelain --untracked-files=no) ]]; then source_status=uncommitted; fi
umask 077
stage=$(mktemp -d)
cleanup(){ rm -rf "$stage"; }
trap cleanup EXIT
mkdir "$stage/pertime"
cp -a "$api/." "$stage/pertime/"
cp -a "$web" "$stage/pertime/web"
cp "$repo/VERSION" "$stage/pertime/"
cp "$repo/docs/deployment/RELEASE_INFRASTRUCTURE.md" "$stage/pertime/DEPLOYMENT.md"
cp "$repo/docs/deployment/OPERATIONS_AND_RECOVERY.md" "$stage/pertime/OPERATIONS.md"
cp "$repo/docs/deployment/BETA_PACKAGE.md" "$stage/pertime/START_HERE.md"
cp "$repo/docs/deployment/RELEASE_GATE.md" "$stage/pertime/RELEASE_GATE.md"
cp "$repo/docs/integrations/PAYMENT_SETTLEMENT.md" "$stage/pertime/PAYMENTS.md"
cp "$repo/docs/integrations/SMS_OUTBOX.md" "$stage/pertime/SMS.md"
cp "$repo/infrastructure/release.env.example" "$stage/pertime/release.env.example"
cp "$repo/infrastructure/run-local-acceptance.sh" "$repo/infrastructure/seed-synthetic-data.sh" "$repo/infrastructure/seed-synthetic-data.sql" "$repo/infrastructure/check-synthetic-data.sh" "$stage/pertime/"
cp "$repo/docs/deployment/SYNTHETIC_ACCEPTANCE_DATA.md" "$stage/pertime/SAMPLE_DATA.md"
python3 - "$stage/pertime" "$version" "$commit" "$source_status" <<'PY'
import datetime,hashlib,json,pathlib,sys
root=pathlib.Path(sys.argv[1])
required=["PerTime.Api.dll","PerTime.Api.deps.json","PerTime.Api.runtimeconfig.json","web/index.html","web/ngsw.json","web/manifest.webmanifest"]
assert all((root/p).is_file() for p in required)
libs=json.loads((root/"PerTime.Api.deps.json").read_text())["libraries"]
assert not any("sqlite" in k.lower() for k in libs)
assert any(k.lower()==f"pertime.api/{sys.argv[2]}".lower() for k in libs), "unexpected compiled API version"
files={}
for p in sorted(root.rglob("*")):
    if p.is_file():
        assert not p.is_symlink()
        assert p.suffix.lower() not in {".pem",".pfx",".key",".db",".sqlite",".pgdump"}
        assert not p.name.startswith(".env") and p.name!="appsettings.Development.json"
        files[str(p.relative_to(root))]=hashlib.sha256(p.read_bytes()).hexdigest()
(root/"RELEASE.json").write_text(json.dumps({"product":"PerTime","version":sys.argv[2],"gitCommit":sys.argv[3],"builtUtc":datetime.datetime.now(datetime.timezone.utc).isoformat(),
    "sourceStatus":sys.argv[4],"deploymentStatus":"unpublished-candidate","filesSha256":files},indent=2)+"\n")
print("Versioned release inventory validated:",len(files),"files; no SQLite, private key or database files.")
PY
archive="pertime-$version-${commit:0:12}.tar.gz"
[[ ! -e "$destination/$archive" ]]
tar -C "$stage" -czf "$destination/$archive" pertime
(cd "$destination" && sha256sum "$archive" > "$archive.sha256" && sha256sum -c "$archive.sha256")
printf 'Verified release candidate: %s\n' "$destination/$archive"
