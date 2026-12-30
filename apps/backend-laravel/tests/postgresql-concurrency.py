#!/usr/bin/env python3
"""Real PostgreSQL + concurrent HTTP integration. Never targets an existing database.

Requirements: Linux/macOS, PHP CLI, PostgreSQL client/server, Composer dependencies.
Provide a newly created empty database named pertime_test_<unique>, DB_HOST, DB_PORT,
DB_USERNAME, DB_PASSWORD (optional for trust), and PERTIME_PG_INTEGRATION=1.
The runner creates schema and fictional records only, then stops its own HTTP server.
It does NOT drop/truncate a database; the caller owns disposal of the dedicated database.
"""
from __future__ import annotations

import base64
import concurrent.futures
import datetime
import json
import os
import pathlib
import re
import secrets
import signal
import socket
import subprocess
import threading
import time
import uuid
import urllib.error
import urllib.request
from zoneinfo import ZoneInfo

ROOT = pathlib.Path(__file__).resolve().parents[1]
env = os.environ.copy()
assert env.get("PERTIME_PG_INTEGRATION") == "1", "Explicit PostgreSQL integration opt-in required"
database = env.get("DB_DATABASE", "")
assert re.fullmatch(r"pertime_test_[a-z0-9_]+", database), "Refuse non-test database name"
assert env.get("DB_HOST") in ("localhost", "127.0.0.1", "::1"), "Use local/disposable PostgreSQL only"
assert env.get("DB_USERNAME"), "Dedicated database user required"
env.update(
    APP_ENV="local",
    APP_DEBUG="false",
    APP_KEY="base64:" + base64.b64encode(secrets.token_bytes(32)).decode(),
    DB_CONNECTION="pgsql",
    DB_URL="",
    PERTIME_LOCAL_TEST_AUTH="true",
    PERTIME_KAVENEGAR_OTP_ENABLED="false",
    PERTIME_KAVENEGAR_API_KEY="",
    PERTIME_OTP_KEY="",
    CACHE_STORE="database",
    LOG_LEVEL="warning",
    PHP_CLI_SERVER_WORKERS="4",
    PGHOST=env["DB_HOST"],
    PGPORT=env.get("DB_PORT", "5432"),
    PGUSER=env["DB_USERNAME"],
    PGPASSWORD=env.get("DB_PASSWORD", ""),
    PGDATABASE=database,
)
# Dedicated test identity values are fabricated and use the existing reserved fixture range.
fixture = """
INSERT INTO accounts (mobile, display_name, active, created_at, updated_at) VALUES
 ('09000005001','فرهاد باقری',true,CURRENT_TIMESTAMP,CURRENT_TIMESTAMP),
 ('09000004001','آرمان نوری',true,CURRENT_TIMESTAMP,CURRENT_TIMESTAMP),
 ('09000004002','ریحانه موسوی',true,CURRENT_TIMESTAMP,CURRENT_TIMESTAMP),
 ('09000004003','سامان قاسمی',true,CURRENT_TIMESTAMP,CURRENT_TIMESTAMP),
 ('09000004004','مهسا شریفی',true,CURRENT_TIMESTAMP,CURRENT_TIMESTAMP);
INSERT INTO account_roles (account_id, role)
 SELECT id, CASE WHEN mobile='09000005001' THEN 'provider' ELSE 'customer' END FROM accounts;
INSERT INTO categories(name,active,created_at,updated_at) VALUES ('تعمیرگاه خودرو',true,CURRENT_TIMESTAMP,CURRENT_TIMESTAMP);
INSERT INTO businesses(owner_id,category_id,name,province,city,address,booking_capacity,slot_minutes,created_at,updated_at)
 SELECT a.id,c.id,v.name,'تهران','تهران','نشانی ساختگی',1,30,CURRENT_TIMESTAMP,CURRENT_TIMESTAMP
 FROM accounts a CROSS JOIN categories c CROSS JOIN (VALUES ('مرکز خدمات آفتاب'),('مرکز خدمات باران')) v(name)
 WHERE a.mobile='09000005001';
INSERT INTO services(business_id,category_id,name,active,recurrence_days,created_at,updated_at)
 SELECT id,category_id,'بازدید دوره‌ای',true,90,CURRENT_TIMESTAMP,CURRENT_TIMESTAMP FROM businesses;
INSERT INTO work_intervals(business_id,weekday,ordinal,start_time,end_time)
 SELECT id, d, 1, '09:00','13:00' FROM businesses CROSS JOIN generate_series(0,6) d;
INSERT INTO relationships(business_id,customer_id,mobile,state,requested_at,consented_at,created_at,updated_at)
 SELECT b.id,a.id,a.mobile,'granted',CURRENT_TIMESTAMP,CURRENT_TIMESTAMP,CURRENT_TIMESTAMP,CURRENT_TIMESTAMP
 FROM businesses b CROSS JOIN accounts a WHERE a.mobile IN ('09000004001','09000004002');
"""


def sql(statement: str) -> str:
    result = subprocess.run(
        ["psql", "-X", "-v", "ON_ERROR_STOP=1", "-qAt"], input=statement,
        text=True, capture_output=True, env=env, check=True,
    )
    return result.stdout.strip()


def artisan(*args: str) -> None:
    subprocess.run(["php", "artisan", *args], cwd=ROOT, env=env, check=True, stdout=subprocess.DEVNULL)


def port() -> int:
    with socket.socket() as sock:
        sock.bind(("127.0.0.1", 0))
        return sock.getsockname()[1]


def request(path: str, method="GET", body=None, role=None, cookie=None):
    headers = {"Accept": "application/json", "X-PerTime-Identity": "1"}
    if role:
        headers["X-PerTime-Panel"] = role
    if cookie:
        headers["Cookie"] = cookie
    data = None
    if body is not None:
        data = json.dumps(body).encode()
        headers["Content-Type"] = "application/json"
    req = urllib.request.Request(BASE + path, data=data, method=method, headers=headers)
    opener = urllib.request.build_opener(urllib.request.ProxyHandler({}))
    try:
        with opener.open(req, timeout=15) as result:
            payload = result.read()
            return result.status, json.loads(payload) if payload else None, result.headers
    except urllib.error.HTTPError as error:
        return error.code, None, error.headers


def login(mobile: str, role: str):
    status, challenge, _ = request("/identity/otp/request", "POST", {"mobile": mobile, "role": role})
    assert status == 200 and re.fullmatch(r"\d{4}", challenge["testCode"]), "OTP challenge failed"
    status, identity, headers = request("/identity/otp/verify", "POST", {
        "mobile": mobile, "role": role, "challengeId": challenge["challengeId"], "code": challenge["testCode"],
    })
    assert status == 200, "OTP verification failed"
    cookie = next(c.split(";", 1)[0] for c in headers.get_all("Set-Cookie") if c.startswith("pertime_" + role + "="))
    return identity["accountId"], cookie


def race(*calls):
    barrier = threading.Barrier(len(calls))
    def run(call):
        barrier.wait(timeout=10)
        return call()
    with concurrent.futures.ThreadPoolExecutor(max_workers=len(calls)) as pool:
        return [future.result(timeout=30) for future in [pool.submit(run, x) for x in calls]]


def assert_statuses(results, expected):
    actual = sorted(r[0] for r in results)
    assert actual == sorted(expected), f"Expected statuses {expected}, got {actual}"


assert sql("SELECT current_database();") == database
assert sql("SELECT COUNT(*) FROM information_schema.tables WHERE table_schema='public';") == "0", "Test database must be empty"
artisan("migrate", "--force", "--no-interaction")
artisan("migrate", "--force", "--no-interaction")  # second migration is safe/idempotent
sql(fixture)
assert sql("SELECT count(*) FROM businesses;") == "2"

http_port = port()
BASE = f"http://127.0.0.1:{http_port}/api/v1"
server = subprocess.Popen(
    ["php", "-S", f"127.0.0.1:{http_port}", "public/index.php"],
    cwd=ROOT, env=env, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL,
    start_new_session=True,
)
try:
    for _ in range(80):
        try:
            if request("/status")[0] == 200:
                break
        except (OSError, urllib.error.URLError):
            pass
        time.sleep(0.125)
    else:
        raise AssertionError("PHP HTTP server readiness failed")
    owner, provider_cookie = login("09000005001", "provider")
    customer1, cookie1 = login("09000004001", "customer")
    customer2, cookie2 = login("09000004002", "customer")
    customer3, cookie3 = login("09000004003", "customer")
    customer4, cookie4 = login("09000004004", "customer")
    ids = sql("SELECT id FROM businesses ORDER BY id;").splitlines()
    a, b = ids
    sa, sb = sql("SELECT id FROM services ORDER BY business_id;").splitlines()
    today = datetime.datetime.now(ZoneInfo("Asia/Tehran")).date()
    date1 = (today + datetime.timedelta(days=5)).isoformat()
    date2 = (today + datetime.timedelta(days=6)).isoformat()

    def book(bid, sid, date, cookie):
        return request(f"/operations/customer/businesses/{bid}/bookings", "POST", {
            "date": date, "serviceId": sid, "start": "09:00", "end": "09:30",
        }, "customer", cookie)

    assert_statuses(race(lambda: book(a, sa, date1, cookie1), lambda: book(a, sa, date1, cookie2)), [200, 409])
    assert sql(f"SELECT count(*) FROM bookings WHERE business_id={a} AND date='{date1}' AND status IN ('pending','accepted');") == "1"
    print("PASS: real PostgreSQL concurrent capacity")

    assert_statuses(race(lambda: book(a, sa, date2, cookie1), lambda: book(b, sb, date2, cookie1)), [200, 409])
    assert sql(f"SELECT count(*) FROM bookings WHERE customer_id={customer1} AND date='{date2}' AND status IN ('pending','accepted');") == "1"
    print("PASS: real PostgreSQL cross-business customer overlap")

    issue = request(f"/operations/provider/businesses/{a}/relationships/qr/issue", "POST", {}, "provider", provider_cookie)
    assert issue[0] == 200
    code = issue[1]["code"]
    results = race(
        lambda: request("/operations/customer/relationships/qr/redeem", "POST", {"code": code}, "customer", cookie3),
        lambda: request("/operations/customer/relationships/qr/redeem", "POST", {"code": code}, "customer", cookie4),
    )
    assert_statuses(results, [200, 404])
    assert sql(f"SELECT count(*) FROM relationships WHERE business_id={a} AND state='pending' AND customer_id IS NULL;") == "1"
    assert sql(f"SELECT count(*) FROM relationships WHERE business_id={a} AND state='granted';") == "2"
    winner = next(i for i, result in enumerate(results) if result[0] == 200)
    rid = results[winner][1]["id"]
    winning_cookie = [cookie3, cookie4][winner]

    def decide(state):
        return request(f"/operations/customer/relationships/{rid}/decision", "POST", {"state": state}, "customer", winning_cookie)

    decisions = race(lambda: decide("granted"), lambda: decide("rejected"))
    assert_statuses(decisions, [200, 409])
    assert sql(f"SELECT count(*) FROM consent_events WHERE relationship_id={rid} AND state IN ('granted','rejected');") == "1"
    assert sql(f"SELECT count(*) FROM notifications WHERE account_id={owner} AND kind IN ('relationship_granted','relationship_rejected');") == "1"
    print("PASS: real PostgreSQL one-use membership invitation and isolated consent decision")

    status, payload, _ = request(f"/operations/customer/businesses/{a}/check-in/issue", "POST", {}, "customer", cookie1)
    assert status == 200
    checkin = payload["code"]
    def redeem():
        return request(f"/operations/provider/businesses/{a}/check-in/redeem", "POST", {"code": checkin}, "provider", provider_cookie)
    assert_statuses(race(redeem, redeem), [200, 404])
    print("PASS: real PostgreSQL one-use check-in")
    # Isolated local gateway only. Never invoke a real payment provider.
    cap = request("/operations/provider/payment-capabilities", role="provider", cookie=provider_cookie)
    assert cap[0] == 200 and cap[1] == {"sandboxEnabled": True, "liveGatewayConfigured": False}
    checkout = request(f"/operations/provider/businesses/{a}/payment-checkout", "POST", {
        "purpose": "wallet", "amountRial": "200000", "requestId": str(uuid.uuid4()),
    }, "provider", provider_cookie)
    assert checkout[0] == 200
    intent = checkout[1]["intentId"]
    assert request(f"/operations/provider/businesses/{a}/sms-wallet", role="provider", cookie=provider_cookie)[1]["balanceRial"] == "0"

    def settle():
        return request(f"/operations/provider/payment-checkout/{intent}/decision", "POST", {"decision": "paid"}, "provider", provider_cookie)

    results = race(settle, settle, settle, settle)
    assert_statuses(results, [200] * 4)
    assert all(result[1]["state"] == "settled" for result in results)
    assert sql(f"SELECT count(*) FROM wallet_entries WHERE payment_id={intent};") == "1"
    assert sql(f"SELECT amount_rial FROM wallet_entries WHERE payment_id={intent};") == "200000"
    assert request(f"/operations/provider/businesses/{a}/sms-wallet", role="provider", cookie=provider_cookie)[1]["balanceRial"] == "200000"
    assert request(f"/operations/provider/payment-checkout/{intent}/decision", "POST", {"decision": "failed"}, "provider", provider_cookie)[0] == 409
    print("PASS: real PostgreSQL concurrent local-only payment settlement; exactly one ledger credit, no real money")

    ticket = request("/operations/customer/support", "POST", {
        "subject": "راهنمای رزرو", "body": "درخواست راهنمایی برای نوبت", "requestId": str(uuid.uuid4()),
    }, "customer", cookie1)
    assert ticket[0] == 200
    ticket_id = ticket[1]["id"]
    assert request(f"/operations/customer/support/{ticket_id}", role="customer", cookie=cookie1)[0] == 200
    assert request(f"/operations/customer/support/{ticket_id}", role="customer", cookie=cookie2)[0] == 404
    assert request(f"/operations/provider/support/{ticket_id}", role="provider", cookie=provider_cookie)[0] == 404
    print("PASS: real PostgreSQL support ticket owner read and isolation")

    due = (today + datetime.timedelta(days=1)).isoformat()
    visited = (today - datetime.timedelta(days=100)).isoformat()
    visit = request(f"/operations/provider/businesses/{a}/visits", "POST", {
        "customerId": customer1, "serviceId": sa, "visitedOn": visited,
        "providerDue": due, "requestId": str(uuid.uuid4()),
    }, "provider", provider_cookie)
    assert visit[0] == 201
    visit_id = visit[1]["id"]
    customer_path = f"/operations/customer/businesses/{a}"
    assert request(customer_path + "/preferences", "POST", {
        "weekdays": 127, "enabled": True, "leadDays": 3,
    }, "customer", cookie1)[0] == 204
    assert request(customer_path + "/visit-history", role="customer", cookie=cookie1)[0] == 200
    assert request(customer_path + "/recurring", role="customer", cookie=cookie1)[0] == 200
    with concurrent.futures.ThreadPoolExecutor(max_workers=4) as pool:
        futures = [pool.submit(artisan, "pertime:reminders") for _ in range(4)]
        for future in futures:
            future.result(timeout=30)
    assert sql(f"SELECT count(*) FROM reminder_dispatches WHERE visit_id={visit_id} AND channel='internal';") == "1"
    assert sql(f"SELECT count(*) FROM notifications WHERE account_id={customer1} AND kind='recurring_due';") == "1"
    notification = request("/operations/customer/notifications", role="customer", cookie=cookie1)
    assert notification[0] == 200
    print("PASS: real PostgreSQL visits, recurrence preferences, four concurrent internal reminder workers and one notification")
    old_category = sql(f"SELECT category_id FROM businesses WHERE id={a};")
    new_category = sql("INSERT INTO categories(name,active,created_at,updated_at) VALUES ('فعالیت بعدی',true,CURRENT_TIMESTAMP,CURRENT_TIMESTAMP) RETURNING id;")
    path = f"/operations/provider/businesses/{a}"
    assert request(path + f"/services/{sa}/active", "POST", {"isActive": False}, "provider", provider_cookie)[0] == 204
    results = race(
        lambda: request(path + "/services", "POST", {"categoryId": old_category, "name": "خدمت رقابتی", "intervalDays": 20}, "provider", provider_cookie),
        lambda: request(path + "/category", "POST", {"categoryId": new_category}, "provider", provider_cookie),
    )
    statuses = tuple(r[0] for r in results)
    assert statuses in ((200, 409), (422, 204)), f"Unexpected transition/create race: {statuses}"
    assert sql(f"SELECT count(*) FROM services s JOIN businesses b ON b.id=s.business_id WHERE s.business_id={a} AND s.active AND s.category_id<>b.category_id;") == "0"
    assert sql(f"SELECT category_id FROM services WHERE id={sa};") == old_category
    assert sql(f"SELECT count(*) FROM visits WHERE id={visit_id} AND service_id={sa};") == "1"
    print("PASS: real PostgreSQL category transition/service creation serialization, historical category and visit retained")

    # Customer-initiated affiliation is never an auto-grant, even under overlapping writes.
    membership_path = f"/operations/provider/businesses/{b}/relationships"
    profile_path = f"/operations/customer/explore/{b}"
    public = request(profile_path, role="customer", cookie=cookie3)
    assert public[0] == 200 and public[1]["membershipState"] is None and not public[1]["hasPhoto"]
    assert all(key not in public[1] for key in ("address", "latitude", "longitude", "owner_id", "services", "bookingCapacity"))
    def self_request(cookie):
        return request("/operations/customer/relationships/request", "POST", {"businessId": b}, "customer", cookie)
    results = race(*[lambda: self_request(cookie3) for _ in range(4)])
    assert_statuses(results, [200] * 4)
    relationship = results[0][1]["id"]
    assert all(x[1]["id"] == relationship and x[1]["direction"] == "customer" and x[1]["state"] == "pending" for x in results)
    assert sql(f"SELECT count(*) FROM consent_events WHERE relationship_id={relationship};") == "1"
    assert sql(f"SELECT count(*) FROM notifications WHERE account_id={owner} AND kind='relationship_customer_pending';") == "1"
    assert request(f"/operations/customer/businesses/{b}/booking-options", role="customer", cookie=cookie3)[0] == 404
    assert request(f"/operations/customer/relationships/{relationship}/decision", "POST", {"state":"granted"}, "customer", cookie3)[0] == 409
    def owner_decide(state):
        return request(membership_path + f"/{relationship}/decision", "POST", {"state":state}, "provider", provider_cookie)
    decisions = race(lambda: owner_decide("granted"), lambda: owner_decide("rejected"))
    assert_statuses(decisions, [200, 409])
    state = sql(f"SELECT state FROM relationships WHERE id={relationship};")
    assert state in ("granted", "rejected")
    assert sql(f"SELECT count(*) FROM consent_events WHERE relationship_id={relationship};") == "2"
    assert request(profile_path, role="customer", cookie=cookie3)[1]["membershipState"] == state
    assert request(f"/operations/customer/businesses/{b}/booking-options", role="customer", cookie=cookie3)[0] == (200 if state == "granted" else 404)
    assert self_request(cookie3)[0] == 409
    print("PASS: real PostgreSQL parallel customer request idempotency, directional owner decision race, public projection and private-access gating")
    # A provider invitation racing a self-request returns one row/direction and does not grant.
    overlap = race(lambda: self_request(cookie4), lambda: request(membership_path,"POST",{"mobile":"09000004004"},"provider",provider_cookie))
    assert_statuses(overlap,[200,200])
    second = overlap[0][1]["id"]
    assert all(result[1]["id"] == second and result[1]["state"] == "pending" and result[1]["direction"] == overlap[0][1]["direction"] for result in overlap)
    assert sql(f"SELECT count(*) FROM consent_events WHERE relationship_id={second};") == "1"
    assert request(f"/operations/customer/businesses/{b}/booking-options", role="customer",cookie=cookie4)[0] == 404
    print("PASS: real PostgreSQL cross-direction invitation/request race preserves one pending consent")

    # Central administrator uses the same business/service lock order as provider retirement.
    password = secrets.token_hex(18)
    subprocess.run(["php", "artisan", "pertime:admin", "pg-parity-admin"], cwd=ROOT, env=env,
        input=password+"\n"+password+"\n", text=True, check=True, stdout=subprocess.DEVNULL)
    status, _, headers = request("/identity/admin/login","POST",
        {"username":"pg-parity-admin","password":password},"admin")
    assert status == 200
    admin_cookie = next(c.split(";",1)[0] for c in headers.get_all("Set-Cookie") if c.startswith("pertime_admin="))
    admin_path = f"/operations/admin/services/{sb}"
    prior = sql(f"SELECT business_id||':'||category_id||':'||coalesce(duration_minutes::text,'NULL') FROM services WHERE id={sb};")
    revision = {"name":"بازدید دوره‌ای","intervalDays":3,"recurrenceUnit":"month"}
    assert request(admin_path,"POST",revision,"provider",provider_cookie)[0] == 403
    assert request(admin_path,"POST",revision,"admin",admin_cookie)[0] == 200
    listed = request("/operations/admin/services",role="admin",cookie=admin_cookie)[1]
    assert any(x["id"]==sb and x["editable"] and x["recurrenceUnit"]=="month" and x["status"]=="3" for x in listed)
    race_result = race(
        lambda: request(admin_path,"POST",dict(revision,intervalDays=4),"admin",admin_cookie),
        lambda: request(f"/operations/provider/businesses/{b}/services/{sb}/active","POST",{"isActive":False},"provider",provider_cookie),
    )
    assert tuple(r[0] for r in race_result) in ((200,204),(409,204))
    assert sql(f"SELECT active FROM services WHERE id={sb};") == "f"
    assert sql(f"SELECT business_id||':'||category_id||':'||coalesce(duration_minutes::text,'NULL') FROM services WHERE id={sb};")==prior
    assert request(admin_path,"POST",revision,"admin",admin_cookie)[0]==409
    print("PASS: real PostgreSQL administrator recurrence revision and provider retirement serialization")

finally:
    os.killpg(server.pid, signal.SIGTERM)
    server.wait(timeout=10)

print("All PostgreSQL migration and concurrent HTTP checks passed.")
