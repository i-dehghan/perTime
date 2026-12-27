#!/bin/sh
set -eu

fail() { printf '%s\n' "$1" >&2; exit 1; }
# Restrict every template substitution to plain DNS/IPv4 authorities, with an
# optional numeric port: no spaces, newlines, shell or Nginx directives.
authority() {
    case "$1" in ''|*[!A-Za-z0-9.:-]*) return 1 ;; esac
    printf '%s\n' "$1" | grep -Eq '^[A-Za-z0-9][A-Za-z0-9.-]*(:[0-9]{1,5})?$' || return 1
    case "$1" in *:*) p="${1##*:}"; [ "$p" -gt 0 ] && [ "$p" -le 65535 ] || return 1 ;; esac
}
PERTIME_PANEL=$(cat /etc/pertime/panel-role)
case "$PERTIME_PANEL" in customer|provider|admin) ;; *) fail "Invalid baked-in panel role" ;; esac
authority "${PERTIME_PUBLIC_HOST:-}" || fail "Set PERTIME_PUBLIC_HOST to the exact public hostname or IPv4 authority."
authority "${PERTIME_API_UPSTREAM:-}" || fail "Set PERTIME_API_UPSTREAM to the private API hostname or IPv4 authority."
case "$PERTIME_API_UPSTREAM" in *:*) ;; *) fail "PERTIME_API_UPSTREAM requires an explicit HTTPS port." ;; esac
authority "${PERTIME_API_TLS_NAME:-}" || fail "Set PERTIME_API_TLS_NAME to the trusted API certificate DNS name."
case "$PERTIME_API_TLS_NAME" in *:*) fail "PERTIME_API_TLS_NAME must not contain a port." ;; esac
for file in /run/pertime/web.crt /run/pertime/web.key /run/pertime/api-ca.crt; do
    [ -s "$file" ] && [ -r "$file" ] || fail "Required TLS file missing or unreadable: $file"
done
export PERTIME_PANEL PERTIME_PUBLIC_HOST PERTIME_API_UPSTREAM PERTIME_API_TLS_NAME
envsubst '${PERTIME_PANEL} ${PERTIME_PUBLIC_HOST} ${PERTIME_API_UPSTREAM} ${PERTIME_API_TLS_NAME}' \
    </etc/pertime/panel.conf.template >/tmp/pertime-panel.conf
nginx -t -c /etc/pertime/nginx.conf
exec nginx -c /etc/pertime/nginx.conf -g 'daemon off;'
