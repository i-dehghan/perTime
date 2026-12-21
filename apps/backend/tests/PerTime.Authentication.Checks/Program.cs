using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using PerTime.Api;
using PerTime.Identity;
using PerTime.Identity.Postgres;
using PerTime.Operations;
using PerTime.Operations.Postgres;

var connection = Environment.GetEnvironmentVariable("PERTIME_AUTH_TEST_CONNECTION")
    ?? throw new InvalidOperationException("Set a disposable local PostgreSQL connection.");
var parsed = new NpgsqlConnectionStringBuilder(connection);
if (parsed.Host != "127.0.0.1" || parsed.Database is null || !parsed.Database.StartsWith("pertime_test_", StringComparison.Ordinal))
    throw new InvalidOperationException("Only a disposable loopback test database is permitted.");
var identityOptions = new DbContextOptionsBuilder<IdentityDbContext>().UseNpgsql(connection).Options;
await using (var identity = new IdentityDbContext(identityOptions)) await identity.Database.MigrateAsync();
await using (var operations = new OperationsDbContext(OperationsDbContext.Configure(new(), connection).Options))
{
    await operations.Database.MigrateAsync();
    var account = new Account { Id = Guid.NewGuid(), Mobile = "+989000000001", DisplayName = "Synthetic account", CreatedUtc = DateTimeOffset.UtcNow };
    var provider = new Account { Id = Guid.NewGuid(), Mobile = "+989000000002", DisplayName = "Synthetic provider", CreatedUtc = DateTimeOffset.UtcNow };
    operations.Accounts.AddRange(account, provider);
    operations.AccountRoles.Add(new AccountRole { AccountId = provider.Id, Role = "provider" });
    operations.AccountRoles.Add(new AccountRole { AccountId = account.Id, Role = "customer" });
    await operations.SaveChangesAsync();
}
using var rsa = RSA.Create(2048);
var request = new CertificateRequest("CN=localhost", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddHours(1));
var builder = WebApplication.CreateBuilder();
builder.Logging.ClearProviders(); // Synthetic delivery data must never be logged.
builder.Configuration["ConnectionStrings:PerTime"] = connection;
builder.Configuration["Identity:OtpKey"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
builder.WebHost.ConfigureKestrel(k => k.Listen(IPAddress.Loopback, 0, listen => listen.UseHttps(certificate)));
builder.Services.AddDbContext<OperationsDbContext>(o => o.UseNpgsql(connection));
builder.Services.AddAccountAuthentication(builder.Configuration);
var delivery = new TestDelivery();
builder.Services.AddSingleton<IOtpDelivery>(delivery);
await using var app = builder.Build();
app.UseAuthentication(); app.UseAuthorization(); app.UseRateLimiter(); app.MapIdentityEndpoints();
await app.StartAsync();
try
{
    var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
    var cookies = new CookieContainer();
    using var handler = new HttpClientHandler
    {
        CookieContainer = cookies,
        ServerCertificateCustomValidationCallback = (_, cert, _, _) => cert?.Thumbprint == certificate.Thumbprint
    };
    using var client = new HttpClient(handler) { BaseAddress = new Uri(address) };
    const string mobile = "09000000001";
    const string wrongRoleMobile = "09000000002";
    const string unknownMobile = "09000000003";
    const string root = "/api/v1/identity";
    Check((await client.GetAsync(root + "/me")).StatusCode == HttpStatusCode.Unauthorized, "Anonymous access denied");
    Check((await client.PostAsJsonAsync(root + "/otp/request", new { mobile })).StatusCode == HttpStatusCode.Forbidden, "Missing write header rejected");
    client.DefaultRequestHeaders.Add("X-PerTime-Identity", "1");
    var issued = await client.PostAsJsonAsync(root + "/otp/request", new { mobile });
    Check(issued.IsSuccessStatusCode, "Issued OTP");
    var challenge = await issued.Content.ReadFromJsonAsync<Challenge>() ?? throw new Exception("No challenge");
    Check((await client.PostAsJsonAsync(root + "/otp/request", new { mobile })).StatusCode == HttpStatusCode.TooManyRequests, "Resend blocked");
    var validCode = delivery.Take();
    var wrongCode = validCode == "000000" ? "000001" : "000000";
    Check((await client.PostAsJsonAsync(root + "/otp/verify", new { mobile, challenge.ChallengeId, code = wrongCode, role = "customer" })).StatusCode == HttpStatusCode.Unauthorized, "Incorrect code denied");
    var verified = await client.PostAsJsonAsync(root + "/otp/verify", new { mobile, challenge.ChallengeId, code = validCode, role = "customer" });
    Check(verified.IsSuccessStatusCode, "Valid code signs in");
    var cookie = verified.Headers.GetValues("Set-Cookie").Single();
    Check(cookie.Contains("__Host-pertime-session=") && cookie.Contains("httponly", StringComparison.OrdinalIgnoreCase)
        && cookie.Contains("secure", StringComparison.OrdinalIgnoreCase) && cookie.Contains("samesite=strict", StringComparison.OrdinalIgnoreCase)
        && !cookie.Contains("domain=", StringComparison.OrdinalIgnoreCase), "Secure host-only cookie");
    Check((await client.GetAsync(root + "/me")).IsSuccessStatusCode, "Authenticated session");
    Check((await client.PostAsJsonAsync(root + "/otp/verify", new { mobile, challenge.ChallengeId, code = validCode, role = "admin" })).StatusCode == HttpStatusCode.Unauthorized, "Replay denied");
    var wrongRole = await client.PostAsJsonAsync(root + "/otp/request", new { mobile = wrongRoleMobile });
    var roleChallenge = await wrongRole.Content.ReadFromJsonAsync<Challenge>() ?? throw new Exception("Missing challenge");
    Check((await client.PostAsJsonAsync(root + "/otp/verify", new { mobile = wrongRoleMobile, roleChallenge.ChallengeId, code = delivery.Take(), role = "admin" })).StatusCode == HttpStatusCode.Unauthorized, "Unassigned role denied");
    var unknown = await client.PostAsJsonAsync(root + "/otp/request", new { mobile = unknownMobile });
    var unknownChallenge = await unknown.Content.ReadFromJsonAsync<Challenge>() ?? throw new Exception("Missing challenge");
    Check((await client.PostAsJsonAsync(root + "/otp/verify", new { mobile = unknownMobile, unknownChallenge.ChallengeId, code = delivery.Take(), role = "admin" })).StatusCode == HttpStatusCode.Unauthorized, "No auto provisioning");
    client.DefaultRequestHeaders.Remove("X-PerTime-Identity");
    Check((await client.PostAsJsonAsync(root + "/logout", new { })).StatusCode == HttpStatusCode.Forbidden, "Logout requires same-origin write header");
    client.DefaultRequestHeaders.Add("X-PerTime-Identity", "1");
    Check((await client.PostAsJsonAsync(root + "/logout", new { })).StatusCode == HttpStatusCode.NoContent, "Logout");
    Check((await client.GetAsync(root + "/me")).StatusCode == HttpStatusCode.Unauthorized, "Session revoked");
    cookies.SetCookies(client.BaseAddress, cookie.Split(';')[0] + "; Path=/; Secure");
    Check((await client.GetAsync(root + "/me")).StatusCode == HttpStatusCode.Unauthorized, "Revoked cookie cannot be replayed");
    const string registrationMobile = "09000000004";
    var registration = await client.PostAsJsonAsync(root + "/otp/request", new { mobile = registrationMobile });
    var registerChallenge = await registration.Content.ReadFromJsonAsync<Challenge>() ?? throw new Exception("Registration challenge missing");
    var registerCode = delivery.Take();
    var invalid = registerCode == "000000" ? "000001" : "000000";
    Check((await client.PostAsJsonAsync(root + "/customer/register", new { mobile = registrationMobile, registerChallenge.ChallengeId, code = invalid, displayName = "Synthetic registration" })).StatusCode == HttpStatusCode.Unauthorized, "Registration requires valid OTP");
    Check((await client.PostAsJsonAsync(root + "/customer/register", new { mobile = registrationMobile, registerChallenge.ChallengeId, code = registerCode, displayName = "Synthetic registration", role = "admin" })).IsSuccessStatusCode, "Explicit customer registration");
    var profile = await client.GetFromJsonAsync<Profile>(root + "/me");
    Check(profile?.Role == "customer", "Registration ignores unchecked requested role");
    Check((await client.PostAsJsonAsync(root + "/customer/register", new { mobile = registrationMobile, registerChallenge.ChallengeId, code = registerCode, displayName = "Synthetic registration" })).StatusCode == HttpStatusCode.Unauthorized, "Registration OTP replay denied");
    Console.WriteLine("HTTPS OTP, cookie, authorization, replay, cooldown, provisioning, registration and logout checks passed.");
}
finally { await app.StopAsync(); }

static void Check(bool condition, string description)
{
    if (!condition) throw new InvalidOperationException(description);
}

internal sealed record Challenge(Guid ChallengeId);
internal sealed record Profile(string Role);
internal sealed class TestDelivery : IOtpDelivery
{
    private string? code;
    public Task SendAsync(IranianMobileNumber destination, string code, CancellationToken ct)
    {
        this.code = code;
        return Task.CompletedTask;
    }
    public string Take() => Interlocked.Exchange(ref code, null) ?? throw new InvalidOperationException("Missing delivery.");
}
