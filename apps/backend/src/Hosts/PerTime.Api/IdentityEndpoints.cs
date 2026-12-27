using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using PerTime.Api;
using PerTime.Identity;
using PerTime.Operations.Postgres;

public static class IdentityEndpoints
{
    public static void MapIdentityEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/v1/identity").WithTags("Identity");
        group.AddEndpointFilter(async (context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = "no-store";
            return await next(context);
        });
        group.MapPost("/mobile-format", ValidateMobileFormat)
            .WithSummary("Validate the syntax of an Iranian mobile number");
        var sandbox = app.Services.GetService<SandboxAuthentication>();
        group.MapGet("/access-mode", (HttpContext context) =>
        {
            var enabled = sandbox is not null && SandboxAuthentication.IsLocalRequest(context);
            return Results.Ok(new { testAuthentication = enabled, adminPasswordEnabled = enabled && sandbox!.AdminPasswordEnabled, independentSessions = true });
        });
        if (sandbox?.AdminPasswordEnabled == true)
            group.MapPost("/admin/login", LoginSandboxAdmin).RequireRateLimiting("sandbox-admin-login");
        group.MapPost("/otp/request", RequestOtp).RequireRateLimiting("otp-request");
        group.MapPost("/otp/verify", VerifyOtp).RequireRateLimiting("otp-verify");
        group.MapPost("/customer/register", (RegisterCustomerRequest request,HttpContext context,CancellationToken ct)=>RegisterAccount(request,context,false,ct)).RequireRateLimiting("otp-verify");
        group.MapPost("/provider/register", (RegisterCustomerRequest request,HttpContext context,CancellationToken ct)=>RegisterAccount(request,context,true,ct)).RequireRateLimiting("otp-verify");
        group.MapGet("/me",async(HttpContext context,CancellationToken ct)=>{
            if(!Guid.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier),out var accountId))return Results.Unauthorized();
            var db=context.RequestServices.GetService<OperationsDbContext>();
            if(db is null)return Results.StatusCode(503);
            var account=await db.Accounts.AsNoTracking().Where(a=>a.Id==accountId)
                .Select(a=>new{a.DisplayName,a.Mobile}).SingleOrDefaultAsync(ct);
            if(account is null)return Results.Unauthorized();
            return Results.Ok(new{accountId,role=context.User.FindFirstValue(ClaimTypes.Role),displayName=account.DisplayName,
                maskedMobile="••••"+account.Mobile[^4..]});
        }).RequireAuthorization();
        group.MapPost("/logout", Logout).RequireAuthorization();
    }

    private static Results<NoContent, ValidationProblem> ValidateMobileFormat(
        MobileFormatRequest request, HttpContext context)
    {
        if (!IranianMobileNumber.TryParse(request.Mobile, out _))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["mobile"] = ["Enter an Iranian mobile number in national or international format."]
            });
        }
        return TypedResults.NoContent();
    }

    private static async Task<IResult> RequestOtp(MobileFormatRequest request, HttpContext context, CancellationToken ct)
    {
        if (!AccountAuthentication.IsWriteRequest(context)) return Results.StatusCode(403);
        if (!IranianMobileNumber.TryParse(request.Mobile, out var mobile)) return Results.BadRequest();
        if (request.Role is not null && (request.Role is not ("customer" or "provider" or "admin") ||
            !AccountAuthentication.MatchesPanel(context, request.Role))) return Results.StatusCode(403);
        var challenges = context.RequestServices.GetService<IOtpChallenges>();
        var sandbox = context.RequestServices.GetService<SandboxAuthentication>();
        if (sandbox is not null)
        {
            // Use the ordinary durable, rate-limited challenge; no external delivery or
            // alternative verification secret. No OTP code is ever serialized in live mode.
            if (!SandboxAuthentication.IsLocalRequest(context)) return Results.StatusCode(403);
            if (challenges is null) return Results.StatusCode(503);
            var pending = await challenges.TryIssueAsync(mobile, ct);
            return pending is null ? Results.StatusCode(429) :
                Results.Ok(new { challengeId = pending.ChallengeId, resendSeconds = 60, expiresSeconds = 300, testCode = pending.Code });
        }
        var delivery = context.RequestServices.GetService<IOtpDelivery>();
        if (challenges is null || delivery is null) return Results.StatusCode(503);
        // All syntactically valid destinations take the same path; account existence is not disclosed.
        Guid? id;
        try { id = await new OtpLogin(challenges, delivery).RequestAsync(mobile, ct); }
        catch (SmsTransportException) { return Results.StatusCode(503); }
        return id is null ? Results.StatusCode(429) : Results.Ok(new { challengeId = id, resendSeconds = 60, expiresSeconds = 300 });
    }

    private static async Task<IResult> VerifyOtp(VerifyOtpRequest request, HttpContext context, CancellationToken ct)
    {
        if (!AccountAuthentication.IsWriteRequest(context)) return Results.StatusCode(403);
        if (!IranianMobileNumber.TryParse(request.Mobile, out var mobile) || request.ChallengeId == Guid.Empty ||
            request.Role is not ("customer" or "provider" or "admin")) return Results.BadRequest();
        if (!AccountAuthentication.MatchesPanel(context, request.Role)) return Results.StatusCode(403);
        var challenges = context.RequestServices.GetService<IOtpChallenges>();
        var delivery = context.RequestServices.GetService<IOtpDelivery>();
        var sandbox = context.RequestServices.GetService<SandboxAuthentication>();
        var sessions = context.RequestServices.GetService<AccountSessions>();
        var db = context.RequestServices.GetService<OperationsDbContext>();
        var accounts = context.RequestServices.GetService<CustomerAccounts>();
        if (sandbox is not null && (!SandboxAuthentication.IsLocalRequest(context) || request.Role == "admin"))
            return Results.StatusCode(403);
        if (challenges is null || sessions is null || db is null ||
            (sandbox is null ? delivery is null : accounts is null)) return Results.StatusCode(503);

        if (!await challenges.TryConsumeAsync(mobile, request.ChallengeId, request.Code, ct))
            return Results.Unauthorized();
        Guid? accountId;
        if (sandbox is not null)
        {
            // Local acceptance tests create a unique global account for each verified
            // mobile. Existing profiles are preserved, and only self-service roles may be granted.
            const string testName = "کاربر پرتایم";
            accountId = request.Role == "provider"
                ? await accounts!.RegisterProviderVerifiedAsync(mobile.CanonicalValue, testName, ct)
                : await accounts!.RegisterVerifiedAsync(mobile.CanonicalValue, testName, ct);
        }
        else
        {
            // Live OTP confirms possession only. Never register or grant a requested role during sign-in.
            accountId = await db.Accounts.AsNoTracking().Where(a => a.Mobile == mobile.CanonicalValue)
                .Select(a => (Guid?)a.Id).SingleOrDefaultAsync(ct);
        }
        if (accountId is null) return Results.Unauthorized();
        var issued = await sessions.IssueAsync(accountId.Value, request.Role, TimeSpan.FromHours(24), ct);
        if (issued is null) return Results.Unauthorized();
        return await SignIn(context, sessions, issued, ct);
    }

    private static async Task<IResult> RegisterAccount(RegisterCustomerRequest request, HttpContext context,bool provider, CancellationToken ct)
    {
        if (!AccountAuthentication.IsWriteRequest(context) ||
            !AccountAuthentication.MatchesPanel(context, provider ? "provider" : "customer")) return Results.StatusCode(403);
        if (!IranianMobileNumber.TryParse(request.Mobile, out var mobile) || request.ChallengeId == Guid.Empty ||
            request.DisplayName?.Trim() is not { Length: > 0 and <= 120 } name || name.Any(char.IsControl))
            return Results.BadRequest();

        var challenges = context.RequestServices.GetService<IOtpChallenges>();
        var delivery = context.RequestServices.GetService<IOtpDelivery>();
        var sessions = context.RequestServices.GetService<AccountSessions>();
        var accounts = context.RequestServices.GetService<CustomerAccounts>();
        var sandbox = context.RequestServices.GetService<SandboxAuthentication>();
        if (sandbox is not null && !SandboxAuthentication.IsLocalRequest(context)) return Results.StatusCode(403);
        if (challenges is null || sessions is null || accounts is null || (sandbox is null && delivery is null))
            return Results.StatusCode(503);
        if (!await challenges.TryConsumeAsync(mobile, request.ChallengeId, request.Code, ct))
            return Results.Unauthorized();
        // Registration is explicit, role-specific and requires verified mobile possession.
        // Provider can create only their own new business; no self-registration grants admin.
        var id = provider ? await accounts.RegisterProviderVerifiedAsync(mobile.CanonicalValue,name,ct)
            : await accounts.RegisterVerifiedAsync(mobile.CanonicalValue,name,ct);
        var issued = await sessions.IssueAsync(id,provider?"provider":"customer",TimeSpan.FromHours(24),ct);
        return issued is null ? Results.Unauthorized() : await SignIn(context, sessions, issued, ct);
    }

    private static async Task<IResult> LoginSandboxAdmin(SandboxAdminRequest request, HttpContext context, CancellationToken ct)
    {
        if (!AccountAuthentication.IsWriteRequest(context) || !SandboxAuthentication.IsLocalRequest(context) ||
            !AccountAuthentication.MatchesPanel(context, "admin"))
            return Results.StatusCode(403);
        var sandbox = context.RequestServices.GetService<SandboxAuthentication>();
        if (sandbox?.AdminPasswordEnabled != true || !sandbox.ValidateCredentials(request.Username, request.Password))
            return Results.Unauthorized();
        var db = context.RequestServices.GetService<OperationsDbContext>();
        var sessions = context.RequestServices.GetService<AccountSessions>();
        if (db is null || sessions is null) return Results.StatusCode(503);
        var id = await db.Accounts.AsNoTracking().Where(a => a.Mobile == sandbox.AdminMobile)
            .Select(a => (Guid?)a.Id).SingleOrDefaultAsync(ct);
        if (id is null) return Results.Unauthorized();
        var issued = await sessions.IssueAsync(id.Value, "admin", TimeSpan.FromHours(24), ct);
        return issued is null ? Results.Unauthorized() : await SignIn(context, sessions, issued, ct);
    }

    private static async Task<IResult> SignIn(HttpContext context, AccountSessions sessions, IssuedSession issued, CancellationToken ct)
    {
        var role = issued.Identity.Role;
        var name = AccountAuthentication.RoleCookie(role);
        await sessions.RevokeForRoleAsync(context.Request.Cookies[name], role, ct);
        await RevokeLegacyForRole(context, sessions, role, ct);
        context.Response.Cookies.Append(name, issued.Token, AccountAuthentication.CookieOptions(issued.Identity.ExpiresUtc));
        return Results.Ok(new { accountId = issued.Identity.AccountId, role = issued.Identity.Role, expiresUtc = issued.Identity.ExpiresUtc });
    }

    private static async Task<IResult> Logout(HttpContext context, CancellationToken ct)
    {
        if (!AccountAuthentication.IsWriteRequest(context)) return Results.StatusCode(403);
        var sessions = context.RequestServices.GetRequiredService<AccountSessions>();
        var role = context.User.FindFirstValue(ClaimTypes.Role);
        var cookie = context.Features.Get<AccountAuthentication.SessionCookie>();
        if (role is null || cookie is null) return Results.Unauthorized();
        await sessions.RevokeForRoleAsync(cookie.Value, role, ct);
        context.Response.Cookies.Delete(cookie.Name, AccountAuthentication.CookieOptions(DateTimeOffset.UnixEpoch));
        if (cookie.Name != AccountAuthentication.LegacyCookie)
            await RevokeLegacyForRole(context, sessions, role, ct);
        return Results.NoContent();
    }

    private static async Task RevokeLegacyForRole(HttpContext context, AccountSessions sessions, string role, CancellationToken ct)
    {
        if (await sessions.RevokeForRoleAsync(context.Request.Cookies[AccountAuthentication.LegacyCookie], role, ct))
            context.Response.Cookies.Delete(AccountAuthentication.LegacyCookie, AccountAuthentication.CookieOptions(DateTimeOffset.UnixEpoch));
    }

    private sealed record SandboxAdminRequest(string? Username, string? Password);
    private sealed record MobileFormatRequest(string? Mobile, string? Role = null);
    private sealed record VerifyOtpRequest(string? Mobile, Guid ChallengeId, string? Code, string? Role);
    private sealed record RegisterCustomerRequest(string? Mobile, Guid ChallengeId, string? Code, string? DisplayName);
}
