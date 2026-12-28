using PerTime.Operations;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace PerTime.Api;

public static class AccountAuthentication
{
    internal const string Scheme = "PerTimeSession";
    internal const string LegacyCookie = "__Host-pertime-session";
    internal const string PanelHeader = "X-PerTime-Panel";
    private static readonly string[] Roles = ["customer", "provider", "admin"];

    internal static string RoleCookie(string role) => LegacyCookie + "-" + role;

    internal static SessionCookie? SelectCookie(HttpRequest request)
    {
        if (request.Headers.TryGetValue(PanelHeader, out var panel))
        {
            if (panel.Count != 1 || panel[0] is not ("customer" or "provider" or "admin")) return null;
            var role = panel[0]!;
            var name = RoleCookie(role);
            if (request.Cookies.TryGetValue(name, out var token)) return new(name, token, role);
            return request.Cookies.TryGetValue(LegacyCookie, out var legacy) ? new(LegacyCookie, legacy, role) : null;
        }

        // Headerless browser requests (including protected photos) can use their
        // role-scoped endpoint. Authorization still enforces the validated role.
        if (request.Path.StartsWithSegments("/api/v1/operations", out var suffix))
        {
            var role = suffix.Value?.Split('/', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.ToLowerInvariant();
            if (role is "customer" or "provider" or "admin")
            {
                var name = RoleCookie(role);
                if (request.Cookies.TryGetValue(name, out var token)) return new(name, token, role);
                if (request.Cookies.TryGetValue(LegacyCookie, out var fallback) &&
                    Roles.Any(candidate => request.Cookies.ContainsKey(RoleCookie(candidate))))
                    return new(LegacyCookie, fallback, role);
            }
        }

        // A browser WebSocket does not expose custom headers. Its fixed route
        // selects only the corresponding role cookie; session validation and
        // endpoint authorization still have to prove that role.
        if (request.Path.Value is "/api/v1/realtime/customer" or "/api/v1/realtime/provider")
        {
            var role=request.Path.Value!.EndsWith("/customer",StringComparison.Ordinal)?"customer":"provider";
            var name=RoleCookie(role);
            return request.Cookies.TryGetValue(name,out var token)?new(name,token,role):null;
        }

        // Preserve unambiguous single-cookie clients, never guess which panel
        // to use for identity operations when a browser holds multiple cookies.
        SessionCookie? selected = request.Cookies.TryGetValue(LegacyCookie, out var legacyToken)
            ? new(LegacyCookie, legacyToken, null) : null;
        foreach (var role in Roles)
        {
            var name = RoleCookie(role);
            if (!request.Cookies.TryGetValue(name, out var token)) continue;
            if (selected is not null) return null;
            selected = new(name, token, role);
        }
        return selected;
    }

    internal sealed record SessionCookie(string Name, string Value, string? Role);
    internal const string RequestHeader = "X-PerTime-Identity";

    public static void AddHttpAccountAuthentication(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddAuthentication(Scheme).AddScheme<AuthenticationSchemeOptions, SessionAuthenticationHandler>(Scheme, _ => { });
        services.AddAuthorization();
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy("otp-request", context => SourceLimit(context, 10));
            options.AddPolicy("otp-verify", context => SourceLimit(context, 30));
            options.AddPolicy("sandbox-admin-login", context => SourceLimit(context, 10));
            options.AddPolicy("check-in", context => SourceLimit(context, 30));
            options.AddPolicy("membership-invite", context => SourceLimit(context, 30));
            options.AddPolicy("push-subscription", context => SourceLimit(context, 20));
        });
    }

    private static RateLimitPartition<string> SourceLimit(HttpContext context, int permitLimit) =>
        RateLimitPartition.GetSlidingWindowLimiter(context.Connection.RemoteIpAddress?.MapToIPv6().ToString() ?? "unknown",
            _ => new SlidingWindowRateLimiterOptions
            {
                PermitLimit = permitLimit,
                Window = TimeSpan.FromMinutes(1),
                SegmentsPerWindow = 6,
                QueueLimit = 0
            });

    internal static bool IsWriteRequest(HttpContext context) =>
        context.Request.IsHttps && context.Request.Headers.TryGetValue(RequestHeader, out var value)
        && value.Count == 1 && value[0] == "1";

    // A role selector is optional for existing API clients; when a panel supplies
    // one (or its edge pins one), do not issue a session for a different role.
    internal static bool MatchesPanel(HttpContext context, string role) =>
        !context.Request.Headers.TryGetValue(PanelHeader, out var panel) ||
        (panel.Count == 1 && string.Equals(panel[0], role, StringComparison.Ordinal));

    internal static CookieOptions CookieOptions(DateTimeOffset expires) => new()
    {
        Secure = true, HttpOnly = true, SameSite = SameSiteMode.Strict, Path = "/",
        Expires = expires, IsEssential = true
    };
}

internal sealed class SessionAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.IsHttps || AccountAuthentication.SelectCookie(Request) is not { } cookie ||
            (Context.RequestServices.GetService<SandboxAuthentication>() is not null && !SandboxAuthentication.IsLocalRequest(Context)))
            return AuthenticateResult.NoResult();
        var sessions = Context.RequestServices.GetService<IAccountSessions>();
        if (sessions is null) return AuthenticateResult.NoResult();
        var session = await sessions.ValidateAsync(cookie.Value, Context.RequestAborted);
        if (session is null || (cookie.Role is not null && session.Role != cookie.Role))
            return AuthenticateResult.Fail("Invalid or expired session.");
        Context.Features.Set(cookie);
        var identity = new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, session.AccountId.ToString()),
            new Claim(ClaimTypes.Role, session.Role),
            new Claim("sid", session.SessionId.ToString())
        ], Scheme.Name);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name));
    }
}
