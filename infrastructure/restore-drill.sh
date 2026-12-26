#!/usr/bin/env bash
# Never restores into an existing database; only a uniquely named local synthetic drill.
set -euo pipefail
: "${PERTIME_ALLOW_DISPOSABLE_DATABASES:?Set to 1 for an isolated PostgreSQL server.}"
[[ "$PERTIME_ALLOW_DISPOSABLE_DATABASES" = 1 && "${PGHOST:-}" = "127.0.0.1" ]] || exit 2
: "${PGPORT:?Set local port.}"
: "${PGUSER:?Set local test role.}"
: "${PGDATABASE:?Set the synthetic source database.}"
[[ "$PGDATABASE" =~ ^pertime_test_[a-zA-Z0-9_]+$ ]] || exit 2
archive=${1:?Pass backup archive path}
base=$(basename "$archive")
dir=$(cd "$(dirname "$archive")" && pwd)
(cd "$dir" && sha256sum --check "$base.sha256")
target="pertime_test_restore_$(openssl rand -hex 6)"
createdb "$target"
pg_restore --exit-on-error --no-owner --no-acl --dbname="$target" "$archive"
for table in accounts account_roles account_sessions businesses business_photos customer_saved_businesses customer_relationships consent_events membership_invitations business_services visits visit_field_values service_field_definitions service_visit_field_values bookings notifications sms_wallet_entries sms_deliveries sms_tariff_revisions verified_wallet_payments payment_intents sandbox_gateway_transactions initial_admin_audit support_tickets support_messages business_subscriptions capacity_watches; do
  source_count=$(psql -At -v ON_ERROR_STOP=1 -c "select count(*) from pertime.$table")
  restored_count=$(psql -d "$target" -At -v ON_ERROR_STOP=1 -c "select count(*) from pertime.$table")
  [[ "$source_count" = "$restored_count" ]]
  # Compare deterministic whole-row digests without exporting contents or printing digests.
  query="select md5(coalesce(string_agg(row_digest,'' order by row_digest),'')) from (select md5(row_to_json(t)::text) row_digest from pertime.$table t) q"
  source_digest=$(psql -At -v ON_ERROR_STOP=1 -c "$query")
  restore_digest=$(psql -d "$target" -At -v ON_ERROR_STOP=1 -c "$query")
  [[ "$source_digest" = "$restore_digest" ]]
  printf '%s: %s source/restored records\n' "$table" "$restored_count"
done
for history in __EFMigrationsHistory __PerTimeOperationsMigrationsHistory; do
  before=$(psql -At -v ON_ERROR_STOP=1 -c "select count(*) from public.\"$history\"")
  after=$(psql -d "$target" -At -v ON_ERROR_STOP=1 -c "select count(*) from public.\"$history\"")
  [[ "$before" = "$after" && "$after" -gt 0 ]]
done
printf 'Restore drill passed into new database %s (retained for inspection).\n' "$target"
