using PerTime.Operations;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Npgsql;
using Microsoft.EntityFrameworkCore;
using PerTime.Identity.Postgres;
using PerTime.Identity;
using PerTime.Operations.Postgres;
using PerTime.Api;

var migrateIdentity = args is ["--migrate-identity"];
var migrateOperations = args is ["--migrate-operations"];
var bootstrapAdmin=args is ["--bootstrap-initial-admin"];
var builder = WebApplication.CreateBuilder(migrateIdentity || migrateOperations || bootstrapAdmin ? [] : args);
if(bootstrapAdmin)
{
    if(!builder.Configuration.GetValue<bool>("Release:AllowInitialAdminBootstrap"))
        throw new InvalidOperationException("Explicit operator approval is required for initial administrator provisioning.");
    if(!IranianMobileNumber.TryParse(builder.Configuration["Release:InitialAdminMobile"],out var mobile))
        throw new InvalidOperationException("An existing verified account mobile must be configured.");
    var connection=builder.Configuration.GetConnectionString("PerTime")??throw new InvalidOperationException("Set the approved target PostgreSQL connection.");
    await using var db=new OperationsDbContext(OperationsDbContext.Configure(new DbContextOptionsBuilder<OperationsDbContext>(),connection).Options);
    var outcome=await new InitialAdminProvisioner(db,TimeProvider.System).BootstrapAsync(mobile!.CanonicalValue,default);
    if(outcome is not (InitialAdminOutcome.Created or InitialAdminOutcome.AlreadyProvisioned))
        throw new InvalidOperationException("Initial administrator provisioning refused; no role was changed.");
    Console.WriteLine(outcome==InitialAdminOutcome.Created?"Initial administrator provisioned.":"Initial administrator already provisioned.");
    return;
}
if(migrateOperations)
{
    if(!builder.Environment.IsDevelopment())throw new InvalidOperationException("The local migration command requires Development.");
    var connection=builder.Configuration.GetConnectionString("PerTime")??throw new InvalidOperationException("Set the local PerTime database connection.");
    await using var db=new OperationsDbContext(OperationsDbContext.Configure(new DbContextOptionsBuilder<OperationsDbContext>(),connection).Options);
    await db.Database.MigrateAsync();
    return;
}
if (migrateIdentity)
{
    if (!builder.Environment.IsDevelopment())
    {
        throw new InvalidOperationException("The local migration command requires Development.");
    }

    var connection = builder.Configuration.GetConnectionString("PerTime")
        ?? throw new InvalidOperationException("Set the local PerTime database connection.");
    var options = new DbContextOptionsBuilder<IdentityDbContext>().UseNpgsql(connection).Options;
    await using var database = new IdentityDbContext(options);
    await database.Database.MigrateAsync();
    return;
}
LocalSmsSettings.Load(builder);
SandboxAuthentication? localAcceptanceAuthentication=null;
if(builder.Configuration.GetValue<bool>("LocalAcceptance:Enabled"))
{
#if LOCAL_ACCEPTANCE
    if(string.Equals(builder.Configuration["LocalAcceptance:Provider"],"SQLite",StringComparison.OrdinalIgnoreCase))
    {
        await LocalWorkspaceHost.RunAsync(builder, acceptanceMode:true);
        return;
    }
    localAcceptanceAuthentication=await LocalAcceptanceBootstrap.ConfigureAsync(builder);
#else
    throw new InvalidOperationException("Automatic local acceptance is not included in the release package.");
#endif
}
var sandboxAuthentication=localAcceptanceAuthentication??SandboxAuthentication.Configure(builder.Configuration,builder.Environment);
if (builder.Configuration.GetValue<bool>("Workspace:Enabled") || builder.Configuration.GetValue<bool>("Demo:Enabled"))
{
#if LOCAL_WORKSPACE
    await LocalWorkspaceHost.RunAsync(builder);
    return;
#else
    throw new InvalidOperationException("The production package does not include the local workspace.");
#endif
}
builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole();
builder.Services.AddProblemDetails();
if(builder.Configuration.GetConnectionString("PerTime") is {Length:>0} operationsConnection)
    builder.Services.AddDbContext<OperationsDbContext>(options=>options.UseNpgsql(operationsConnection,npgsql=>npgsql.MigrationsHistoryTable("__PerTimeOperationsMigrationsHistory")));
var sandboxPayments=SandboxPaymentConfiguration.Enabled(builder.Configuration,builder.Environment);
if(sandboxPayments)
{
    builder.Services.AddScoped<SandboxPayments>();
    builder.Services.AddScoped<ISandboxPayments>(sp => sp.GetRequiredService<SandboxPayments>());
}
if(sandboxAuthentication is not null)builder.Services.AddSingleton(sandboxAuthentication);
builder.Services.AddAccountAuthentication(builder.Configuration);
builder.Services.AddSingleton<BookingRealtimeBus>();
builder.Services.AddSingleton<IBookingChangePublisher>(sp=>sp.GetRequiredService<BookingRealtimeBus>());
builder.Services.AddOpenApi("v1");
builder.Services.AddHealthChecks().AddCheck<PostgresReadinessCheck>("postgres", timeout: TimeSpan.FromSeconds(5));

var app = builder.Build();
if (PanelProxyTrust.Configure(app.Configuration) is { } proxyOptions)
{
    if (sandboxAuthentication is not null)
        throw new InvalidOperationException("Panel proxy forwarding is not permitted for isolated sandbox authentication.");
    app.UseForwardedHeaders(proxyOptions);
}
var productionSandboxDatabase=app.Environment.IsProduction() &&
    SandboxAuthentication.IsDedicatedDatabase(app.Configuration.GetConnectionString("PerTime"));
app.UseExceptionHandler();
app.UseStatusCodePages();
if(productionSandboxDatabase)
{
    // Keep diagnostics reachable but never serve data or product pages from a
    // dedicated sandbox database, even if a deployment ignores readiness.
    app.Use(async (context,next)=>{
        if(!context.Request.Path.StartsWithSegments("/health"))
        {
            context.Response.Headers.CacheControl="no-store";
            context.Response.StatusCode=503;
            return;
        }
        await next();
    });
}
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/api/v1/identity") ||
        context.Request.Path.StartsWithSegments("/api/v1/operations"))
        context.Response.Headers.CacheControl = "no-store";
    await next();
});
app.UseWebSockets(new WebSocketOptions { KeepAliveInterval=TimeSpan.FromSeconds(20) });
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options =>
    {
        options.DocumentTitle = "PerTime API";
        options.SwaggerEndpoint("/openapi/v1.json", "PerTime API v1");
    });

}

// Serve the built Angular PWA from the same HTTPS origin. The old local configuration
// remains development-only; production requires an explicit built web root.
var webRoot=app.Configuration["Web:Root"] ?? (app.Environment.IsDevelopment()?app.Configuration["Preview:WebRoot"]:null);
if(!string.IsNullOrWhiteSpace(webRoot))
{
    var fullPath=Path.GetFullPath(webRoot);
    if(!File.Exists(Path.Combine(fullPath,"index.html")))
        throw new InvalidOperationException("The configured PerTime web root must contain the built application.");
    app.Environment.WebRootFileProvider=new PhysicalFileProvider(fullPath);
    app.UseDefaultFiles();
    app.UseStaticFiles(new StaticFileOptions{OnPrepareResponse=context=>{
        if(context.File.Name is "index.html" or "ngsw.json" or "ngsw-worker.js" or "manifest.webmanifest")
            context.Context.Response.Headers.CacheControl="no-cache";
    }});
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
app.MapOperationsReadEndpoints();
app.MapRecurringWriteEndpoints();
app.MapNotificationEndpoints();
app.MapBookingEndpoints();
app.MapBookingRealtime();
app.MapAppointmentReminderEndpoints();
app.MapCheckInEndpoints();
app.MapSubscriptionEndpoints();
app.MapWalletEndpoints();
app.MapPaymentReadEndpoints();
app.MapSandboxPaymentEndpoints(sandboxPayments);
app.MapConsentEndpoints();
app.MapSupportEndpoints();
app.MapAdminReportEndpoints();
app.MapCatalogEndpoints();
app.MapProviderBusinessEndpoints();
app.MapBusinessPhotoEndpoints();
app.MapVisitEndpoints();
app.MapCapacityEndpoints();
app.Run();

internal sealed record ServiceStatus(bool Ready);

internal sealed class PostgresReadinessCheck(IConfiguration configuration,IWebHostEnvironment environment) : IHealthCheck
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
            if(environment.IsProduction() && SandboxAuthentication.IsDedicatedDatabase(connectionString))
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
