# Monitoring, backups and recovery (Stage 54)

## Monitoring

- `/health/live` reports process liveness independently of PostgreSQL.
- In Production, `/health/ready` checks connection and both EF migration histories;
  an empty/unmigrated or unreachable database is 503 (do not direct traffic there).
  Development keeps its existing connection-only integration contract.
- The API uses JSON logs. Keep request bodies, phone numbers, OTP values, provider
  keys, session and QR tokens out of logs. Do not export the Kavenegar request URI.
- The built-in ASP.NET runtime/request meters plus `PerTime.Operations` provide
  aggregate reminder counts, successful/failed passes, pass duration and last
  successful UTC epoch second. The latter is 0 until the first successful pass.
  No identifiers, personal data or message payloads are exported. Read with a
  securely authorized process-local metrics collector, e.g. dotnet-counters.
- External monitoring/alerts are not provisioned. Suggested alert conditions:
  readiness failure on repeated probes, failed worker passes, and last success
  older than twice the configured interval when the worker is explicitly enabled.
  Select a protected metrics destination and retention policy before going live.

## Backup and recovery

Backups contain private customer information. Only run on an explicitly
authorized database, with a least-privilege backup role and a private
encrypted-at-rest destination. The script does not encrypt itself; configure
storage encryption and separate approved off-site retention before production.
The archive is a PostgreSQL custom format, restricted to file mode 0600, with
SHA-256 integrity file. It is not uploaded or committed.

```sh
# PGHOST, PGPORT, PGUSER, PGDATABASE, and secure PGPASSWORD are supplied externally.
export PERTIME_ALLOW_BACKUP=1
export PERTIME_BACKUP_DIRECTORY=/private/encrypted/approved-backups
bash infrastructure/backup-postgres.sh
```

A restore drill intentionally supports only a fresh, uniquely named
`pertime_test_restore_*` database on loopback, from an explicitly synthetic
`pertime_test_*` source. It never uses --clean, drops or overwrites an existing
DB. Validate checksum, schema migration histories and deterministic row counts
and digests for central data tables without printing record data. Keep test
databases for inspection. Use a separate production recovery plan, including
verified backup, maintenance window, explicit approval, protected credentials,
and RPO/RTO agreed with the owner. Never restore over production automatically.

```sh
export PERTIME_ALLOW_DISPOSABLE_DATABASES=1
# PGHOST=127.0.0.1; PGDATABASE=pertime_test_*; local disposable server only.
bash infrastructure/restore-drill.sh /path/to/synthetic.pgdump
```
