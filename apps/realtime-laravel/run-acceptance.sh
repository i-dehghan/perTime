#!/usr/bin/env bash
# Uses an isolated disposable SQLite fixture, never a project/production DB.
set -euo pipefail
repo=$(cd "$(dirname "$0")/../.." && pwd)
scratch=$(mktemp -d)
pids=()
api_pid=
cleanup() {
  test -z "$api_pid" || kill -- "-$api_pid" 2>/dev/null || true
  for pid in "${pids[@]}"; do kill "$pid" 2>/dev/null || true; done
  wait || true
  # Only this synthetic fixture's dedicated scratch directory.
  rm -rf "$scratch"
}
trap cleanup EXIT
mkdir -p "$scratch/storage/"{app/private,framework/cache,framework/sessions,framework/views,logs}
touch "$scratch/db.sqlite"
export APP_ENV=local APP_KEY="base64:$(openssl rand -base64 32)" DB_CONNECTION=sqlite DB_DATABASE="$scratch/db.sqlite" DB_URL=
export LARAVEL_STORAGE_PATH="$scratch/storage" APP_CONFIG_CACHE="$scratch/config.php" CACHE_STORE=array SESSION_DRIVER=array
export PERTIME_LOCAL_TEST_AUTH=true PERTIME_LOCAL_OTP_RESEND_SECONDS=0 PERTIME_KAVENEGAR_OTP_ENABLED=false PERTIME_KAVENEGAR_REMINDER_ENABLED=false PERTIME_LOCAL_PAYMENT_SANDBOX=false
export PERTIME_REALTIME_SYNTHETIC_TEST=true
export PERTIME_TEST_API="http://127.0.0.1:${PERTIME_TEST_API_PORT:-18150}"
export PERTIME_CUSTOMER_TEST_URL="http://127.0.0.1:${PERTIME_TEST_CUSTOMER_PORT:-18151}"
export PERTIME_PROVIDER_TEST_URL="http://localhost:${PERTIME_TEST_PROVIDER_PORT:-18152}"
export PERTIME_ADMIN_TEST_URL="http://[::1]:${PERTIME_TEST_ADMIN_PORT:-18153}"
export PERTIME_REALTIME_PORT="${PERTIME_TEST_REALTIME_PORT:-18154}"
export PERTIME_API_TARGET="$PERTIME_TEST_API" PERTIME_REALTIME_API_TARGET="$PERTIME_TEST_API" PERTIME_REALTIME_DEVELOPMENT=true
export PERTIME_REALTIME_TARGET="ws://127.0.0.1:$PERTIME_REALTIME_PORT"
export PERTIME_REALTIME_ORIGINS=$(node -e 'console.log(JSON.stringify({[process.env.PERTIME_CUSTOMER_TEST_URL]: ["customer"], [process.env.PERTIME_PROVIDER_TEST_URL]: ["provider"]}))')
export PERTIME_TEST_ADMIN=synthetic-panel-admin PERTIME_TEST_ADMIN_PASSWORD=$(openssl rand -hex 18)
(
  cd "$repo/apps/backend-laravel"
  php artisan migrate --force >/dev/null
  php artisan db:seed --class=DevelopmentSeeder --force >/dev/null
  printf '%s\n%s\n' "$PERTIME_TEST_ADMIN_PASSWORD" "$PERTIME_TEST_ADMIN_PASSWORD" | php artisan pertime:admin "$PERTIME_TEST_ADMIN" >/dev/null
)
# Laravel's built-in local server is test-only. Run independent HTTP workers
# so periodic authenticated gateway checks do not block a booking write.
(
  cd "$repo/apps/backend-laravel"
  exec setsid env PHP_CLI_SERVER_WORKERS=4 php -S "127.0.0.1:${PERTIME_TEST_API_PORT:-18150}" -t public public/index.php
) > "$scratch/laravel.log" 2>&1 &
api_pid=$!
await_http() {
  local url="$1"
  for i in $(seq 1 60); do curl --noproxy '*' -fsS "$url" >/dev/null 2>&1 && return; sleep 1; done
  echo "Loopback test server not ready" >&2; exit 1
}
await_http "$PERTIME_TEST_API/api/v1/status"
if [[ "${PERTIME_TEST_BROWSER_ONLY:-}" != "true" ]]; then
  node "$repo/apps/realtime-laravel/integration.mjs"
fi
if [[ "${PERTIME_TEST_NO_BROWSER:-}" != "true" ]]; then
  (
    cd "$repo/apps/realtime-laravel"
    exec node gateway.mjs
  ) > "$scratch/realtime.log" 2>&1 &
  pids+=("$!")
  for role in customer provider admin; do
    case "$role" in
      customer) host=127.0.0.1; port=${PERTIME_TEST_CUSTOMER_PORT:-18151}; url=$PERTIME_CUSTOMER_TEST_URL ;;
      provider) host=localhost; port=${PERTIME_TEST_PROVIDER_PORT:-18152}; url=$PERTIME_PROVIDER_TEST_URL ;;
      admin) host=::1; port=${PERTIME_TEST_ADMIN_PORT:-18153}; url=$PERTIME_ADMIN_TEST_URL ;;
    esac
    (
      cd "$repo/apps/web-react"
      exec node node_modules/vite/bin/vite.js preview --mode "$role" --host "$host" --port "$port"
    ) > "$scratch/$role.log" 2>&1 &
    pids+=("$!")
    await_http "$url/api/v1/status"
  done
  (
    cd "$repo/apps/web-react"
    node e2e/independent-panels.mjs
  )
fi
