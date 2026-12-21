using System.Net;
using System.Security.Cryptography;
using System.Text;
using Npgsql;
using PerTime.Identity;

namespace PerTime.Api;

/// <summary>Local acceptance-test authentication. Only explicit, isolated environments can
/// issue an OTP to the browser or authenticate a configured, existing administrator.</summary>
public sealed class SandboxAuthentication
{
    // Shared deterministic marker of the isolated synthetic dataset (seed script).
    public static readonly Guid SampleAdminMarker = Guid.Parse("53300000-0000-4000-8000-000000000099");

    private readonly byte[]? usernameDigest;
    private readonly byte[]? passwordDigest;
#if LOCAL_ACCEPTANCE
    private byte[]? localVerifierSalt;
#endif

    private SandboxAuthentication(string? username, string? password, string? adminMobile)
    {
        usernameDigest = username is null ? null : Digest(username);
        passwordDigest = password is null ? null : Digest(password);
        AdminMobile = adminMobile;
    }

#if LOCAL_ACCEPTANCE
    // Public, intentionally test-only verifier for the owner-selected local acceptance account.
    // The password itself is never in source and this method is not compiled into Release.
    internal static SandboxAuthentication CreateLocalAcceptanceAdministrator()
    {
        var authentication = new SandboxAuthentication("iman", null, "+989000009999")
        {
            localVerifierSalt = Convert.FromHexString("a6474f4dd6bdb08af637b7d4d46dece3")
        };
        authentication.localVerifierDigest = Convert.FromHexString("844f28b93d6f72c1e1f358724613df8d7aedcf617976414106d5e02b82578dc8");
        return authentication;
    }
    private byte[]? localVerifierDigest;
#endif

    public string? AdminMobile { get; }
    public bool AdminPasswordEnabled => AdminMobile is not null;

    public static SandboxAuthentication? Configure(IConfiguration configuration, IWebHostEnvironment environment)
    {
        if (!configuration.GetValue<bool>("Identity:SandboxEnabled")) return null;
        if (!environment.IsDevelopment() && !environment.IsStaging())
            throw new InvalidOperationException("Sandbox authentication cannot be enabled in Production.");
        NpgsqlConnectionStringBuilder db;
        try { db = new(configuration.GetConnectionString("PerTime") ?? ""); }
        catch (ArgumentException) { throw new InvalidOperationException("Sandbox authentication requires an isolated PostgreSQL database."); }

        if (db.Host is not ("127.0.0.1" or "localhost" or "::1") ||
            db.Database is not { Length: > 0 } name ||
            !name.StartsWith("pertime_sandbox_", StringComparison.Ordinal) ||
            configuration.GetValue<bool>("Kavenegar:OtpEnabled") ||
            configuration.GetValue<bool>("Kavenegar:ReminderEnabled") ||
            configuration.GetValue<bool>("Kavenegar:ReconciliationEnabled") ||
            configuration.GetValue<bool>("Workspace:Enabled") ||
            configuration.GetValue<bool>("Demo:Enabled"))
            throw new InvalidOperationException("Sandbox authentication requires isolated loopback PostgreSQL, disabled workspace and disabled external SMS.");

        if (string.IsNullOrWhiteSpace(configuration["Identity:OtpKey"]))
            throw new InvalidOperationException("Sandbox authentication requires the Identity OTP key.");

        // Administrator password support is optional. When selected, bind it to a specific,
        // existing administrator account. Never provision or grant an administrator role.
        var username = configuration["Identity:SandboxAdminUsername"];
        var password = configuration["Identity:SandboxAdminPassword"];
        var mobile = configuration["Identity:SandboxAdminMobile"];
        if (username is null && password is null && mobile is null) return new(null, null, null);
        if (username is not { Length: > 0 and <= 120 } || string.IsNullOrWhiteSpace(username) || username.Any(char.IsControl) ||
            password is not { Length: > 0 and <= 256 } || string.IsNullOrWhiteSpace(password) || password.Any(char.IsControl) ||
            !IranianMobileNumber.TryParse(mobile, out var adminMobile))
            throw new InvalidOperationException("Sandbox administrator authentication requires username, password and an existing administrator mobile.");
        return new(username, password, adminMobile.CanonicalValue);
    }

    // An isolated DB is not enough. Prevent the test-only shortcuts from being used by
    // remotely connected clients or by a request claiming a non-local HTTP Host header.
    public static bool IsLocalRequest(HttpContext context)
    {
        if (!context.Request.IsHttps ||
            context.Connection.RemoteIpAddress is not { } address ||
            !IPAddress.IsLoopback(address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address) ||
            context.Request.Host.Host is not ("localhost" or "127.0.0.1" or "[::1]" or "::1"))
            return false;
        // A browser-supplied Origin, when present, must name this exact HTTPS origin.
        // Local test clients without an Origin still need the existing write header.
        if (!context.Request.Headers.TryGetValue("Origin", out var value)) return true;
        return value.Count == 1 && Uri.TryCreate(value[0], UriKind.Absolute, out var origin) &&
            origin.Scheme == "https" && origin.Host.Equals(context.Request.Host.Host, StringComparison.OrdinalIgnoreCase) &&
            origin.Port == (context.Request.Host.Port ?? 443) && origin.UserInfo.Length == 0 &&
            origin.AbsolutePath == "/" && origin.Query.Length == 0 && origin.Fragment.Length == 0;
    }

    public static bool IsDedicatedDatabase(string? connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString)) return false;
        try
        {
            return new NpgsqlConnectionStringBuilder(connectionString).Database is { } name &&
                name.StartsWith("pertime_sandbox_", StringComparison.Ordinal);
        }
        catch (ArgumentException) { return false; }
    }

    public bool ValidateCredentials(string? username, string? password)
    {
        if (usernameDigest is null ||
            username is not { Length: > 0 and <= 120 } || password is not { Length: > 0 and <= 256 }) return false;
#if LOCAL_ACCEPTANCE
        if(localVerifierSalt is not null && localVerifierDigest is not null)
        {
            var candidate=Rfc2898DeriveBytes.Pbkdf2(password,localVerifierSalt,600_000,HashAlgorithmName.SHA256,32);
            return CryptographicOperations.FixedTimeEquals(usernameDigest,Digest(username)) &
                CryptographicOperations.FixedTimeEquals(localVerifierDigest,candidate);
        }
#endif
        if(passwordDigest is null) return false;
        // Evaluate both comparisons and use constant-time digest comparison.
        return CryptographicOperations.FixedTimeEquals(usernameDigest, Digest(username)) &
            CryptographicOperations.FixedTimeEquals(passwordDigest, Digest(password));
    }

    private static byte[] Digest(string value) => SHA256.HashData(Encoding.UTF8.GetBytes(value));
}
