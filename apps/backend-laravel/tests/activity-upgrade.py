#!/usr/bin/env python3
"""Verify additive service-category upgrade against an actual prior checkout.

Usage: PERTIME_ACTIVITY_MIGRATION=1 python3 tests/activity-upgrade.py /path/to/old/apps/backend-laravel
Both checkouts must have their locked dependencies installed. The runner creates
its own synthetic SQLite database and private storage; it never uses an existing
project or production database and cleans only its temporary fixture directory.
"""
from __future__ import annotations

import base64
import os
import pathlib
import secrets
import sqlite3
import subprocess
import sys
import tempfile

ROOT = pathlib.Path(__file__).resolve().parents[1]
TABLES = (
    "businesses", "services", "visits", "bookings", "field_definitions",
    "field_definition_versions", "relationships", "consent_events",
)
assert os.environ.get("PERTIME_ACTIVITY_MIGRATION") == "1", "Explicit isolated migration opt-in required"
assert len(sys.argv) == 2, "Specify the actual previous Laravel application directory"
previous = pathlib.Path(sys.argv[1]).resolve()
assert previous != ROOT and (previous / "artisan").exists() and (previous / "vendor/autoload.php").exists()
assert not (previous / "database/migrations/2026_12_28_000400_service_category_history.php").exists(), "Previous checkout must precede the new migration"


def snapshot(connection: sqlite3.Connection, columns=None):
    result = {}
    for table in TABLES:
        names = columns[table][0] if columns is not None else [column[1] for column in connection.execute(f"PRAGMA table_info({table})")]
        rows = connection.execute(f"SELECT {','.join(names)} FROM {table} ORDER BY id").fetchall()
        result[table] = (names, rows)
    return result


with tempfile.TemporaryDirectory(prefix="pertime-activity-upgrade-") as temporary:
    scratch = pathlib.Path(temporary)
    db = scratch / "synthetic.sqlite"
    db.touch()
    storage = scratch / "storage"
    for folder in ("app/private", "framework/cache", "framework/sessions", "framework/views", "logs"):
        (storage / folder).mkdir(parents=True, exist_ok=True)
    env = os.environ.copy()
    env.update(APP_ENV="local", APP_DEBUG="false", APP_KEY="base64:" + base64.b64encode(secrets.token_bytes(32)).decode(),
               APP_CONFIG_CACHE=str(scratch / "no-config-cache.php"), LARAVEL_STORAGE_PATH=str(storage),
               DB_CONNECTION="sqlite", DB_DATABASE=str(db), DB_URL="", CACHE_STORE="database",
               PERTIME_LOCAL_TEST_AUTH="true", PERTIME_KAVENEGAR_OTP_ENABLED="false", PERTIME_KAVENEGAR_REMINDER_ENABLED="false")

    def artisan(directory, *arguments):
        subprocess.run(["php", "artisan", *arguments], cwd=directory, env=env, check=True, stdout=subprocess.DEVNULL)

    artisan(previous, "migrate", "--force", "--no-interaction")
    artisan(previous, "db:seed", "--class=DevelopmentSeeder", "--force")
    with sqlite3.connect(db) as connection:
        before = snapshot(connection)
        assert len(before["services"][1]) > 0 and len(before["visits"][1]) > 0 and len(before["bookings"][1]) > 0
    artisan(ROOT, "migrate", "--force", "--no-interaction")
    artisan(ROOT, "migrate", "--force", "--no-interaction")
    with sqlite3.connect(db) as connection:
        assert snapshot(connection, before) == before, "Historical rows changed during the upgrade"
        assert connection.execute("SELECT count(*) FROM services s JOIN businesses b ON b.id=s.business_id WHERE s.category_id IS NULL OR s.category_id<>b.category_id").fetchone() == (0,)
        assert not connection.execute("PRAGMA foreign_key_check").fetchall()
        assert [row[3] for row in connection.execute("PRAGMA table_info(services)") if row[1] == "category_id"] == [1]
        assert any(row[2] == "categories" and row[3] == "category_id" for row in connection.execute("PRAGMA foreign_key_list(services)"))
    print("PASS: original row/column snapshots preserved, original category backfilled, FK/non-null and repeat migration:", {name: len(data[1]) for name, data in before.items()})
