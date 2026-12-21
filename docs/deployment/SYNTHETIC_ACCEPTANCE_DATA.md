# Synthetic acceptance dataset (Development / Staging only)

The product uses empty databases by default. For local acceptance, the owner requested
representative businesses, customer relationships, recurring service history and bookings.
The fixture uses the PRD examples of automotive, beauty and medical main categories,
child categories and a vehicle mileage custom field. It includes **six fictional
businesses**, twelve services, nine categories, eight field definitions, four customer
accounts, six provider accounts and one dedicated administrator. No real customer,
physical address, clinical detail, verified payment, plan price or SMS delivery is
included. Example recurrence intervals and work hours are not production defaults.

## Install into a separate disposable PostgreSQL database

1. Create a fresh isolated database with a lowercase name beginning
   `pertime_sandbox_` or `pertime_test_`, on loopback. Apply **both** existing Identity
   and Operations migrations explicitly; do not run the seed against any real data.
2. Keep the application stopped during initial installation and disable all live
   SMS/reconciliation switches. Set `PGHOST=127.0.0.1`, `PGPORT`, `PGUSER` and the
   PostgreSQL credential securely outside source control. The seed wrapper rejects
   PostgreSQL service overrides, non-loopback hosts, production environments,
   unapproved DB prefixes and enabled live SMS.
3. From the repository root run:

   ```bash
   PERTIME_ALLOW_DISPOSABLE_DATABASES=1 ASPNETCORE_ENVIRONMENT=Staging \
     bash infrastructure/seed-synthetic-data.sh pertime_sandbox_acceptance
   ```

The packaged candidate includes the same seed scripts at its root. Use
`run-local-acceptance.sh` (see START_HERE.md) for the complete migrate, seed,
and start flow, or omit `infrastructure/` from the standalone command above
when invoking the scripts from inside the extracted candidate.

This is a transaction: conflicting existing data or an existing unrelated administrator
aborts without writes. The administrator audit marks the complete seed; subsequent runs
perform no changes and preserve existing edits, consent, bookmarks, visits and bookings.
The SQL independently checks the server address and database prefix. The seed is
never run automatically at startup or by migrations. Do not copy the disposable
database or its data into a production database.

## Fixture login numbers

| Panel | Synthetic national-format mobile |
| --- | --- |
| Customer connected to all six businesses | 09000001001 |
| Other customers | 09000001002, 09000001003, 09000001004 |
| Auto repair | 09000002001 |
| Periodic auto service/oil | 09000002002 |
| Barber | 09000002003 |
| Beauty salon | 09000002004 |
| Dental | 09000002005 |
| Physiotherapy | 09000002006 |
| Dedicated administrator account backing configured test username/password | 09000009999 |

These are intentionally fabricated account identifiers used exclusively in the
isolated no-SMS acceptance environment. Do **not** call or message them. Only login
to this dataset via the explicitly enabled sandbox authentication; the admin
credentials are provided separately as runtime settings, never stored in source.
The first customer has granted synthetic consent to all businesses, each provider
has scoped data only, and the repair shop has a separate pending consent request.
The database includes 24 visits with immutable field snapshots, reminders with SMS
disabled, realistic working hours, six upcoming and six historical bookings, plus internal notifications. The recent visits
and historical bookings populate the administrator's weekly chart.
Dates are relative to the first seed execution.

The integration check can be run on an already migrated isolated database:

```bash
PERTIME_ALLOW_DISPOSABLE_DATABASES=1 ASPNETCORE_ENVIRONMENT=Staging \
  bash infrastructure/check-synthetic-data.sh pertime_sandbox_acceptance
```

It verifies the refusal guards, scoped PostgreSQL data, absence of wallet/SMS
activity and byte-stable table digests after a second seed run.
