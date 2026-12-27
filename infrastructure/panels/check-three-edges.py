"""Isolated role-edge integration -- only synthetic local TLS fixtures."""
import json
import base64
import os
import socket
import ssl
import subprocess
from urllib.request import build_opener, HTTPSHandler, ProxyHandler, Request
from urllib.error import HTTPError

ca = os.environ["PERTIME_EDGE_TEST_CA"]
ctx = ssl.create_default_context(cafile=ca)
opener = build_opener(ProxyHandler({}), HTTPSHandler(context=ctx))
hosts = dict(customer="127.0.0.1", provider="127.0.0.2", admin="127.0.0.3")
roots = dict(customer="./#/customer/login", provider="./#/provider/onboarding", admin="./#/admin/login")

def request(role, path, headers=None):
    base = f"https://{hosts[role]}:18443"
    req = Request(base + path, headers=headers or {})
    try:
        with opener.open(req, timeout=10) as response:
            return response.status, response.read(), dict(response.headers)
    except HTTPError as exc:
        return exc.code, exc.read(), dict(exc.headers)

for role, host in hosts.items():
    base = f"https://{host}:18443"
    status, page, _ = request(role, "/")
    assert status == 200 and b"<pertime-admin" in page
    assert request(role, "/health/live")[:2] == (200, b"Healthy")
    manifest = json.loads(request(role, "/manifest.webmanifest")[1])
    assert manifest["id"] == f"./?panel={role}" and manifest["start_url"] == roots[role]
    assert len(manifest["shortcuts"]) == 1 and manifest["shortcuts"][0]["url"] == "./#/" + role
    assert request(role, "/ngsw.json")[0] == 200
    assert request(role, "/swagger/index.html")[0] == 404
    assert request(role, "/api/v1/workspace/businesses")[0] == 404
    assert request(role, "/api/v1/identity/me")[0] == 401
    own_path = f"/api/v1/operations/{role}/probe"
    status, body, headers = request(role, own_path, {
        "X-PerTime-Panel": "admin" if role != "admin" else "customer",
        "Origin": base, "Forwarded": "for=203.0.113.99", "X-Forwarded-For": "203.0.113.99",
    })
    response = json.loads(body)
    assert status == 200 and response["panel"] == role and response["host"] == f"{host}:18443"
    assert response["origin"] == base and not response["spoofed"]
    assert response["forwarded"] and "203.0.113.99" not in response["forwarded"]
    assert {k.lower():v for k,v in headers.items()}["cache-control"] == "no-store"
    assert request(role, own_path, {"Origin": "https://other.invalid"})[0] == 403
    assert request(role, own_path, {"Host": "other.invalid"})[0] == 421
    for other in set(hosts) - {role}:
        assert request(role, f"/api/v1/operations/{other}/probe")[0] == 404
        assert request(role, f"/api/v1/realtime/{other}")[0] == 404
        assert request(role, f"/api/v1/identity/{other}/register")[0] == 404

    # Browser-like WebSocket handshake through a real TLS edge, with the
    # expected role pinned instead of the forged header.
    with socket.create_connection((host, 18443), timeout=10) as raw:
        with ctx.wrap_socket(raw, server_hostname=host) as stream:
            stream.sendall((
                f"GET /api/v1/realtime/{role} HTTP/1.1\r\n"
                f"Host: {host}:18443\r\nOrigin: {base}\r\n"
                "X-PerTime-Panel: other\r\nUpgrade: websocket\r\nConnection: Upgrade\r\n"
                f"Sec-WebSocket-Version: 13\r\nSec-WebSocket-Key: {base64.b64encode(os.urandom(16)).decode()}\r\n\r\n"
            ).encode())
            assert stream.recv(4096).startswith(b"HTTP/1.1 101")

jar = os.environ["PERTIME_EDGE_TEST_JAR"]
def cookie_request(role, seed=False):
    base = f"https://{hosts[role]}:18443"
    url = f"{base}/api/v1/operations/{role}/probe" + ("?seed=1" if seed else "")
    return json.loads(subprocess.check_output([
        "curl", "--noproxy", "*", "--cacert", ca, "-fsS", "-b", jar, "-c", jar, url,
    ]))
# The same client visits each of three IPs. Each existing cookie must remain
# usable on its own host and must not be sent to another host.
open(jar, "w").close()
for role in hosts:
    assert not cookie_request(role, seed=True)["cookie"]
for role in hosts:
    assert cookie_request(role)["cookie"] == f"__Host-pertime-session-{role}=synthetic-fixture"
print("Actual three-origin TLS/role and WebSocket proxy checks passed.")
