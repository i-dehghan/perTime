#!/usr/bin/env bash
# Explicitly authorized backup only. Archive is sensitive, even if stored outside Git.
set -euo pipefail
: "${PERTIME_ALLOW_BACKUP:?Set to 1 only for the database authorized for backup.}"
[[ "$PERTIME_ALLOW_BACKUP" = 1 ]] || exit 2
: "${PGHOST:?Set database host.}"
: "${PGPORT:?Set database port.}"
: "${PGUSER:?Set dedicated backup user.}"
: "${PGDATABASE:?Set database name.}"
: "${PERTIME_BACKUP_DIRECTORY:?Set a private, approved, encrypted-at-rest destination.}"
umask 077
mkdir -p "$PERTIME_BACKUP_DIRECTORY"
archive="$PERTIME_BACKUP_DIRECTORY/pertime-$(date -u +%Y%m%dT%H%M%SZ)-$(openssl rand -hex 4).pgdump"
[[ ! -e "$archive" ]] || exit 2
pg_dump --format=custom --no-owner --no-acl --file="$archive"
pg_restore --list "$archive" >/dev/null
(cd "$PERTIME_BACKUP_DIRECTORY" && sha256sum "$(basename "$archive")" > "$(basename "$archive").sha256")
chmod 600 "$archive" "$archive.sha256"
printf '%s\n' "$archive"
