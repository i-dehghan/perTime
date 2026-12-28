using Microsoft.EntityFrameworkCore;
using PerTime.Identity;
using PerTime.Identity.Postgres;

namespace PerTime.Api;

internal static class IdentityComposition
{
    internal static void AddIdentityInfrastructure(this IServiceCollection services, IConfiguration configuration, string connection, bool otpEnabled)
    {
        services.AddDbContextFactory<IdentityDbContext>(options => options.UseNpgsql(connection));
        if (configuration["Identity:OtpKey"] is not { Length: > 0 } encodedKey) return;
        byte[] key;
        try { key = Convert.FromBase64String(encodedKey); }
        catch (FormatException) { throw new InvalidOperationException("Identity OTP key must be Base64 encoded."); }
        if (key.Length < 32) throw new InvalidOperationException("Identity OTP key requires at least 32 bytes.");
        services.AddSingleton<IOtpChallenges>(sp => new PostgresOtpChallenges(
            sp.GetRequiredService<IDbContextFactory<IdentityDbContext>>(),
            sp.GetRequiredService<TimeProvider>(), key));
        // Provider selected, but no external delivery is enabled by default. Configuration is
        // deliberately explicit; key and approved template are provided outside source control.
        if (otpEnabled)
        {
            LocalSmsSettings.Validate(configuration);
            services.AddSingleton<IOtpDelivery>(_=>LocalSmsSettings.CreateDelivery(configuration));
        }
    }
}
