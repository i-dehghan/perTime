#!/bin/sh
set -eu
fail() { printf '%s\n' "$1" >&2; exit 1; }
authority() {
    case "$1" in ''|*[!A-Za-z0-9.:-]*) return 1 ;; esac
    printf '%s\n' "$1" | grep -Eq '^[A-Za-z0-9][A-Za-z0-9.-]*(:[0-9]{1,5})?$' || return 1
    case "$1" in *:*) p="${1##*:}"; [ "$p" -gt 0 ] && [ "$p" -le 65535 ] || return 1 ;; esac
}
PERTIME_PANEL=$(cat /etc/pertime/panel-role)
case "$PERTIME_PANEL" in
    customer|provider) PERTIME_AUTH_ROUTES="otp/request|otp/verify|$PERTIME_PANEL/register" ;;
    admin) PERTIME_AUTH_ROUTES="admin/login" ;;
    *) fail "Invalid baked-in panel role" ;;
esac
authority "${PERTIME_PUBLIC_HOST:-}" || fail "Set the exact public panel authority."
for a in "${PERTIME_API_UPSTREAM:-}" "${PERTIME_REALTIME_UPSTREAM:-}"; do
    authority "$a" || fail "Set private HTTPS upstreams."
    case "$a" in *:*) ;; *) fail "Upstream requires an explicit HTTPS port." ;; esac
done
for name in "${PERTIME_API_TLS_NAME:-}" "${PERTIME_REALTIME_TLS_NAME:-}"; do
    authority "$name" || fail "Set certificate TLS names."
    case "$name" in *:*) fail "TLS certificate name must not contain a port." ;; esac
done
for file in /run/pertime/web.crt /run/pertime/web.key /run/pertime/api-ca.crt /run/pertime/realtime-ca.crt; do
    [ -s "$file" ] && [ -r "$file" ] || fail "Required TLS file missing or unreadable: $file"
done
export PERTIME_PANEL PERTIME_PUBLIC_HOST PERTIME_AUTH_ROUTES PERTIME_API_UPSTREAM PERTIME_API_TLS_NAME PERTIME_REALTIME_UPSTREAM PERTIME_REALTIME_TLS_NAME
envsubst '${PERTIME_PANEL} ${PERTIME_PUBLIC_HOST} ${PERTIME_AUTH_ROUTES} ${PERTIME_API_UPSTREAM} ${PERTIME_API_TLS_NAME} ${PERTIME_REALTIME_UPSTREAM} ${PERTIME_REALTIME_TLS_NAME}' \
    </etc/pertime/panel.conf.template >/tmp/pertime-panel.conf
nginx -t -c /etc/pertime/nginx.conf
exec nginx -c /etc/pertime/nginx.conf -g 'daemon off;'
