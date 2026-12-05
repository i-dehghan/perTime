using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole();
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi("v1");
builder.Services.AddHealthChecks().AddCheck<PostgresReadinessCheck>("postgres", timeout: TimeSpan.FromSeconds(5));

var app = builder.Build();
app.UseExceptionHandler();
app.UseStatusCodePages();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    var previewPath = app.Configuration["Preview:WebRoot"];
    if (!string.IsNullOrWhiteSpace(previewPath))
    {
        app.Environment.WebRootFileProvider = new PhysicalFileProvider(Path.GetFullPath(previewPath));
        app.UseDefaultFiles();
        app.UseStaticFiles();
    }
}

app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready");
app.MapGet("/api/v1/status", async Task<Ok<ServiceStatus>> (
    HealthCheckService checks, HttpContext context, CancellationToken cancellationToken) =>
{
    context.Response.Headers.CacheControl = "no-store";
    var report = await checks.CheckHealthAsync(cancellationToken);
    return TypedResults.Ok(new ServiceStatus(report.Status == HealthStatus.Healthy));
});
app.MapIdentityEndpoints();
app.Run();

internal sealed record ServiceStatus(bool Ready);

internal sealed class PostgresReadinessCheck(IConfiguration configuration) : IHealthCheck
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
            await using var connection = new NpgsqlConnection(connectionString);
            await connection.OpenAsync(cancellationToken);
            await using var command = new NpgsqlCommand("SELECT 1", connection);
            await command.ExecuteScalarAsync(cancellationToken);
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
