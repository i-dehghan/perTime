#!/usr/bin/env bash
# Verify the explicit seed path on an already migrated disposable acceptance database.
set -euo pipefail
db=${1:?Supply a disposable database name}
here=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)
seed="$here/seed-synthetic-data.sh"

expect_refused() {
  if "$@" >/dev/null 2>&1; then
    echo 'Unsafe synthetic seed invocation was accepted.' >&2; exit 1
  fi
}
expect_refused env PERTIME_ALLOW_DISPOSABLE_DATABASES=0 bash "$seed" "$db"
expect_refused env ASPNETCORE_ENVIRONMENT=Production bash "$seed" "$db"
expect_refused env PGHOST=192.0.2.1 bash "$seed" "$db"
expect_refused env PGHOSTADDR=192.0.2.1 bash "$seed" "$db"
expect_refused env PGSERVICE=unsafe bash "$seed" "$db"
expect_refused env Kavenegar__ReminderEnabled=true bash "$seed" "$db"
expect_refused bash "$seed" postgres

# Also exercise the independent in-database opt-in guard before writing fixtures.
expect_refused psql -X -h 127.0.0.1 -p "${PGPORT:-5432}" -U "$PGUSER" -d "$db"   -v synthetic_seed_authorized=0 -f "$here/seed-synthetic-data.sql"

bash "$seed" "$db"
# Exact scope and relation checks, including consent and snapshot ownership, not just row totals.
PGCLIENTENCODING=UTF8 psql -X -h 127.0.0.1 -p "${PGPORT:-5432}" -U "$PGUSER" -d "$db" -v ON_ERROR_STOP=1 <<'SQL'
DO $$
BEGIN
    IF (SELECT count(*) FROM pertime.accounts WHERE "Id"::text LIKE '53300000-0000-4000-8000-%') <> 11 THEN RAISE EXCEPTION 'Sample account count'; END IF;
    IF (SELECT count(*) FROM pertime.businesses WHERE "OwnerAccountId"::text LIKE '53300000-0000-4000-8000-%') <> 6 THEN RAISE EXCEPTION 'Sample business count'; END IF;
    IF (SELECT count(*) FROM pertime.business_services s JOIN pertime.businesses b ON s."BusinessId"=b."Id" AND s."CategoryId"=b."CategoryId" WHERE b."OwnerAccountId"::text LIKE '53300000-0000-4000-8000-%') <> 12 THEN RAISE EXCEPTION 'Sample service scope'; END IF;
    IF (SELECT count(*) FROM pertime.customer_relationships r JOIN pertime.accounts a ON r."CustomerAccountId"=a."Id" AND r."Mobile"=a."Mobile" WHERE a."Id"='53300000-0000-4000-8000-000000000001' AND r."ConsentState"='granted') <> 6 THEN RAISE EXCEPTION 'Sample customer tenant scope'; END IF;
    IF (SELECT count(*) FROM pertime.customer_relationships WHERE "CustomerAccountId"::text LIKE '53300000-0000-4000-8000-%' AND "ConsentState"='granted') <> 12 THEN RAISE EXCEPTION 'Sample granted consent count'; END IF;
    IF (SELECT count(*) FROM pertime.customer_relationships WHERE "CustomerAccountId"::text LIKE '53300000-0000-4000-8000-%' AND "ConsentState"='pending') <> 1 THEN RAISE EXCEPTION 'Sample pending consent count'; END IF;
    IF EXISTS (SELECT 1 FROM pertime.reminder_preferences p JOIN pertime.customer_relationships r ON p."CustomerRelationshipId"=r."Id" WHERE r."CustomerAccountId"::text LIKE '53300000-0000-4000-8000-%' AND p."SmsEnabled") THEN RAISE EXCEPTION 'Sample SMS opted in'; END IF;
    IF (SELECT count(*) FROM pertime.visits v JOIN pertime.customer_relationships r ON v."BusinessId"=r."BusinessId" AND v."CustomerRelationshipId"=r."Id" JOIN pertime.business_services s ON v."BusinessId"=s."BusinessId" AND v."BusinessServiceId"=s."Id" WHERE r."CustomerAccountId"::text LIKE '53300000-0000-4000-8000-%' AND r."ConsentState"='granted' AND v."BaseDue"-v."VisitedOn"=s."IntervalDays") <> 24 THEN RAISE EXCEPTION 'Sample visit scope and interval'; END IF;
    IF (SELECT count(*) FROM pertime.visit_field_values f JOIN pertime.visits v ON f."VisitId"=v."Id" JOIN pertime.business_services s ON v."BusinessServiceId"=s."Id" JOIN pertime.field_definitions d ON f."DefinitionId"=d."Id" AND f."DefinitionVersion"=d."Version" AND d."CategoryId"=s."CategoryId" JOIN pertime.businesses b ON v."BusinessId"=b."Id" WHERE b."OwnerAccountId"::text LIKE '53300000-0000-4000-8000-%') <> 32 THEN RAISE EXCEPTION 'Sample custom-field snapshot scope'; END IF;
    IF (SELECT count(*) FROM pertime.bookings v JOIN pertime.customer_relationships r ON v."BusinessId"=r."BusinessId" AND v."CustomerRelationshipId"=r."Id" WHERE r."CustomerAccountId"='53300000-0000-4000-8000-000000000001' AND v."Status" IN ('pending','accepted') AND EXISTS (SELECT 1 FROM pertime.work_intervals i WHERE i."BusinessId"=v."BusinessId" AND i."Weekday"=(extract(dow FROM v."Date")::int+1)%7 AND i."Start"<=v."Start" AND i."End">=v."End" AND i."IsActive")) <> 6 THEN RAISE EXCEPTION 'Sample booking schedule'; END IF;
    IF (SELECT count(*) FROM pertime.bookings v JOIN pertime.customer_relationships r ON v."BusinessId"=r."BusinessId" AND v."CustomerRelationshipId"=r."Id" WHERE r."CustomerAccountId"::text LIKE '53300000-0000-4000-8000-%' AND r."CustomerAccountId"<>'53300000-0000-4000-8000-000000000001' AND v."Status"='accepted' AND v."Date"<=(now() AT TIME ZONE 'Asia/Tehran')::date AND EXISTS (SELECT 1 FROM pertime.work_intervals i WHERE i."BusinessId"=v."BusinessId" AND i."Weekday"=(extract(dow FROM v."Date")::int+1)%7 AND i."Start"<=v."Start" AND i."End">=v."End" AND i."IsActive")) <> 6 THEN RAISE EXCEPTION 'Sample historical booking schedule'; END IF;
    IF (SELECT count(*) FROM pertime.visits v JOIN pertime.customer_relationships r ON v."CustomerRelationshipId"=r."Id" WHERE r."CustomerAccountId"::text LIKE '53300000-0000-4000-8000-%' AND v."VisitedOn">=(now() AT TIME ZONE 'Asia/Tehran')::date-6 AND v."VisitedOn"<=(now() AT TIME ZONE 'Asia/Tehran')::date) < 10 THEN RAISE EXCEPTION 'Sample recent weekly visits'; END IF;
    IF (SELECT count(*) FROM pertime.account_roles WHERE "Role"='admin' AND "AccountId"='53300000-0000-4000-8000-000000000099') <> 1 THEN RAISE EXCEPTION 'Sample administrator'; END IF;
    IF EXISTS (SELECT 1 FROM pertime.sms_wallet_entries w JOIN pertime.businesses b ON w."BusinessId"=b."Id" WHERE b."OwnerAccountId"::text LIKE '53300000-0000-4000-8000-%') THEN RAISE EXCEPTION 'Sample wallet entries'; END IF;
    IF EXISTS (SELECT 1 FROM pertime.sms_deliveries WHERE "RecipientAccountId"::text LIKE '53300000-0000-4000-8000-%') THEN RAISE EXCEPTION 'Sample SMS deliveries'; END IF;
END $$;
SQL
# Hash every application table before and after the second invocation, protecting both fixtures
# and any unrelated records. The test DB remains available for browser acceptance.
snapshot() {
  PGCLIENTENCODING=UTF8 psql -X -h 127.0.0.1 -p "${PGPORT:-5432}" -U "$PGUSER" -d "$db" -v ON_ERROR_STOP=1 -At <<'SQL'
SELECT format('SELECT %L,md5(coalesce(string_agg(row_value,'','' ORDER BY row_value),'''')) FROM (SELECT to_jsonb(t)::text AS row_value FROM pertime.%I t) r;',tablename,tablename)
FROM pg_tables WHERE schemaname='pertime' ORDER BY tablename \gexec
SQL
}
before=$(snapshot)
bash "$seed" "$db"
after=$(snapshot)
[[ "$before" == "$after" ]] || { echo 'Synthetic seed rerun changed existing records.' >&2; exit 1; }
echo 'Synthetic seed guards, actual persisted scoped data, zero financial/SMS activity and idempotent rerun passed.'
