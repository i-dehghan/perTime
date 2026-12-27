# Independent panel deployment (Stage 57A)

این مرحله آماده‌سازی سه پنل مستقل پرتایم برای انتشار است؛ **هیچ IP واقعی،
سرور عملیاتی، سرویس پیامک یا پرداخت فعال نشده است**. یک Backend مرکزی HTTPS
و PostgreSQL مشترک باقی می‌ماند. هر پنل یک برنامه Angular با نقطه ورود،
مسیرها، فایل Manifest و Service Worker مستقل و یک Origin عمومی جدا است.

| Panel | Angular project | Entry point | Independent artifact | Example public authority |
|---|---|---|---|---|
| Customer | `customer-panel` | `src/main.customer.ts` | `dist/customer-panel/browser` | `customer.example.invalid` |
| Business/provider | `provider-panel` | `src/main.provider.ts` | `dist/provider-panel/browser` | `provider.example.invalid` |
| Administrator | `admin-panel` | `src/main.admin.ts` | `dist/admin-panel/browser` | `admin.example.invalid` |

The `*.invalid` examples are placeholders, not actual assigned IPs or domains.
Each role starts at its own login or provider onboarding.
Cross-panel hashes fall back to that panel's start route; no portal selector is
bundled in the independent entrypoint. Shared presentation/utilities are still
reused. The old combined `npm start` and `npm run build` explicitly select the
historical `admin` workspace project (all panels) without changing its artifact,
API paths, local SQLite workflow or full release acceptance tests.

## Build and local development

```sh
cd apps/web
npm ci
npm run build:panels
# Or run just one with the usual local HTTPS API proxy:
npm run start:customer # https://localhost:4201
npm run start:provider # https://localhost:4202
npm run start:admin    # https://localhost:4203
```

These independent development builds use the existing `PERTIME_API_TARGET`
configuration and support WebSocket upgrades through the `/api/` proxy. Different
ports on `localhost` are **not** cookie isolation: browsers scope cookies to hosts,
not ports. Only for actual origin isolation use three distinct assigned IPs or
hostnames with valid HTTPS certificates. The three release gateways are not
compatible with the loopback-only SQLite fixture; that fixture stays local.

## Build three release frontends

From the repository root, build each image independently. The build argument
bakes both the frontend registration and the gateway's role into the image.

```sh
docker build -f infrastructure/Dockerfile.panels --build-arg PERTIME_PANEL=customer -t pertime-customer:deployed-candidate .
docker build -f infrastructure/Dockerfile.panels --build-arg PERTIME_PANEL=provider -t pertime-provider:deployed-candidate .
docker build -f infrastructure/Dockerfile.panels --build-arg PERTIME_PANEL=admin -t pertime-admin:deployed-candidate .
```

These commands build only; no image is published automatically. Use
`infrastructure/compose.panels.yaml` for the eventual operator-controlled layout
on a machine with three already assigned IPs. Each frontend maps its **own IP**
port 443 to its internal non-root HTTPS port 8443. The configuration is also
suitable for three separately operated public hosts; use the corresponding
image/service on each host. Set every referenced Compose variable in an ignored
operator environment file (for example `infrastructure/.env.release`), never
commit certificates, private keys or actual credentials. Each per-role `*_IP`
must be a dedicated bound IP, each `*_HOST` its exact DNS hostname or IPv4 as
appearing in the browser's HTTPS authority (without `:443`). Cert SANs must match
those real public authorities. If running on a separate machine, the equivalent
individual container configuration is:

```sh
# Example placeholders; replace only during an authorized deployment.
docker run -d --name pertime-customer --read-only --tmpfs /tmp:mode=1777,nosuid,nodev \
  -p "$CUSTOMER_ASSIGNED_IP:443:8443" \
  -e PERTIME_PUBLIC_HOST="$CUSTOMER_PUBLIC_HOST" \
  -e PERTIME_API_UPSTREAM="$CENTRAL_API_AUTHORITY" \
  -e PERTIME_API_TLS_NAME="$CENTRAL_API_CERT_NAME" \
  -v "$CUSTOMER_TLS_CERT:/run/pertime/web.crt:ro" \
  -v "$CUSTOMER_TLS_KEY:/run/pertime/web.key:ro" \
  -v "$CENTRAL_API_CA:/run/pertime/api-ca.crt:ro" \
  pertime-customer:deployed-candidate
```

Apply the same command to the provider and admin images with their own public
IP, host and TLS files. A separate Nginx `nginx:1.28.3-trixie` runtime (registry tag
verified) runs as the `nginx` user. Certificates and keys must be readable by the
container UID through protected, read-only mounts; restrict host-side ACLs rather
than using world-readable private keys. No CORS bypass or browser-facing central
API URL is needed. The central API is a private HTTPS endpoint with routable DNS,
its own TLS cert SAN matching `PERTIME_API_TLS_NAME`, and explicit bound port in
`PERTIME_API_UPSTREAM`. Its firewall should permit only the three deployment
edges and approved operator/test clients, never expose PostgreSQL. Run the existing
central release image with `Web__Root=` to disable the integrated static portal.
Migration and initial admin provisioning remain the existing explicit operations.

## Authentication, CSRF, caching and real-time transport

- Browser API requests remain same-origin `/api/v1/…`; the trusted edge pins the
  `X-PerTime-Panel` selector to its baked-in role. Production edge paths permit
  only that role under operations/realtime, shared identity endpoints, exact
  role-specific login/registration paths, status and health. All other API paths,
  local workspace routes, other roles, Swagger, and missing resources fail closed.
- Existing server-validated role/tenant permissions stay authoritative; an edge
  selector **does not grant** a role. OTP verification and account registration
  refuse conflicting panel headers before consuming the challenge or granting a
  session. The default combined and existing headerless API clients remain usable.
- Existing session cookies keep `__Host-`, `Secure`, `HttpOnly`, `SameSite=Strict`,
  path `/` and no `Domain`; they belong to the browser's public panel host, not
  the central API hostname, and there is no cross-panel session sharing. HTTPS
  remains end-to-end: the gateway verifies the configured upstream CA and DNS
  name; no insecure upstream mode is offered. Browser writes retain their
  existing `X-PerTime-Identity` guards; the edge rejects an explicit cross-origin
  Origin and unexpected Host, and never opens wildcard CORS.
- `/api/v1/realtime/<role>` supports same-origin WebSocket upgrade. Long connections
  need ordinary heartbeat/reconnect handling and HTTPS. The edge does not inspect
  event payloads, and never substitutes client-supplied role or forwarding headers.
- API caching is disabled and responses marked `no-store`; all three manifests,
  shell and worker metadata revalidate separately. Angular service workers use
  no private API data caches. The edge does not log request query or cookies.
- Behind three gateways, set `PanelProxy__TrustedProxies__0`, `...__1`, `...__2`
  on the central API to the **exact observed private peer IPs** of the edge
  containers/hosts (may be NAT egress IPs). This opt-in configuration trusts one
  `X-Forwarded-For` hop, and only from listed peers; no forwarded proto or host.
  The proxy overrides incoming forwarding headers. Keep the central firewall
  strict and verify source-IP rate limits in the deployment environment. Do not
  enable broad `ASPNETCORE_FORWARDEDHEADERS_ENABLED` auto-trust or put CIDRs/wildcard
  IPs into the explicit peer configuration. See the [official .NET 10 proxy
  guide](https://learn.microsoft.com/en-us/aspnet/core/host-and-deploy/proxy-load-balancer?view=aspnetcore-10.0).

CI is configured to build and inspect three real Nginx containers on isolated loopback IPs,
with an ephemeral synthetic TLS upstream. It exercises host/role/Origin rejection,
independent cookie scopes, verified upstream TLS (bad cert name fails closed),
WebSocket upgrade, non-root UID and separate manifests. It does **not** authorize
public deployment or prove live backend/network settings. The existing actual
SQLite/PostgreSQL auth browser checks additionally exercise wrong-panel challenge
and session issuance denial. Production topology, certificate/CA, endpoint and
firewall decisions must be approved and validated before the deployment gate.
