using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Npgsql;
using PerTime.Identity.Postgres;
using PerTime.Operations.Postgres;

namespace PerTime.Api;

public sealed record ServiceStatus(bool Ready);

public sealed class PostgresReadinessCheck(IConfiguration configuration,IWebHostEnvironment environment) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken)
    {
        var connectionString = configuration.GetConnectionString("PerTime");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return HealthCheckResult.Unhealthy();
        }

        try
        {
            if(environment.IsProduction() && SandboxAuthenticationConfiguration.IsDedicatedDatabase(connectionString))
                return HealthCheckResult.Unhealthy();
            await using var connection = new NpgsqlConnection(connectionString);
            await connection.OpenAsync(cancellationToken);
            await using var command = new NpgsqlCommand("SELECT 1", connection);
            await command.ExecuteScalarAsync(cancellationToken);
            // Development retains the connectivity-only foundation smoke contract.
            // Production cannot report ready before BOTH tracked schemas are migrated.
            if(environment.IsProduction())
            {
                await using var identity=new IdentityDbContext(new DbContextOptionsBuilder<IdentityDbContext>().UseNpgsql(connectionString).Options);
                await using var operations=new OperationsDbContext(OperationsDbContext.Configure(new DbContextOptionsBuilder<OperationsDbContext>(),connectionString).Options);
                if((await identity.Database.GetPendingMigrationsAsync(cancellationToken)).Any() ||
                   (await operations.Database.GetPendingMigrationsAsync(cancellationToken)).Any())
                    return HealthCheckResult.Unhealthy();
                // An isolated sandbox database must never become a ready live system.
                if(await operations.SandboxGatewayTransactions.AnyAsync(cancellationToken) ||
                   await operations.Accounts.AnyAsync(a=>a.Id==SandboxAuthentication.SampleAdminMarker,cancellationToken))
                    return HealthCheckResult.Unhealthy();
            }
            return HealthCheckResult.Healthy();
        }
        catch (NpgsqlException)
        {
            return HealthCheckResult.Unhealthy();
        }
        catch (ArgumentException)
        {
            return HealthCheckResult.Unhealthy();
        }
    }
}
