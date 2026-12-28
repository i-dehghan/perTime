using Npgsql;
using PerTime.Identity;

namespace PerTime.Api;

public static class SandboxAuthenticationConfiguration
{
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
        if (username is null && password is null && mobile is null) return new SandboxAuthentication(null, null, null);
        if (username is not { Length: > 0 and <= 120 } || string.IsNullOrWhiteSpace(username) || username.Any(char.IsControl) ||
            password is not { Length: > 0 and <= 256 } || string.IsNullOrWhiteSpace(password) || password.Any(char.IsControl) ||
            !IranianMobileNumber.TryParse(mobile, out var adminMobile))
            throw new InvalidOperationException("Sandbox administrator authentication requires username, password and an existing administrator mobile.");
        return new SandboxAuthentication(username, password, adminMobile.CanonicalValue);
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

}
