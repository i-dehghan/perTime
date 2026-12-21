#!/usr/bin/env bash
set -euo pipefail

root=$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)
cd "$root"
credentials="$root/.tooling/browser-preview.env"
mkdir -p "$(dirname "$credentials")"
if [[ ! -e "$credentials" ]]; then
  (umask 077; printf 'PERTIME_POSTGRES_PASSWORD=%s\n' "$(openssl rand -hex 24)" > "$credentials")
fi

set -a
source "$credentials"
set +a
export PERTIME_POSTGRES_PORT=0
export ASPNETCORE_ENVIRONMENT=Development
# Legacy engineering fixture only; the normal Development profile now uses the real API.
export Workspace__Enabled=true Demo__Enabled=false
export ASPNETCORE_URLS=http://127.0.0.1:5082
export Preview__WebRoot="$root/apps/web/dist/admin/browser"

test -f "$Preview__WebRoot/index.html"
api="$root/apps/backend/src/Hosts/PerTime.Api/bin/Debug/net10.0/PerTime.Api.dll"
test -f "$api"
compose=(docker compose --project-name pertime-browser-preview -f infrastructure/compose.yaml --profile database-ui)
"${compose[@]}" up -d --wait --wait-timeout 60 postgres adminer

address=$("${compose[@]}" port postgres 5432)
export ConnectionStrings__PerTime="Host=127.0.0.1;Port=${address##*:};Database=pertime;Username=pertime;Password=$PERTIME_POSTGRES_PASSWORD"
dotnet "$api" --migrate-identity
exec dotnet "$api"
