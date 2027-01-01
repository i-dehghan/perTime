using PerTime.Operations;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using PerTime.Api;

var migrateIdentity = args is ["--migrate-identity"];
var migrateOperations = args is ["--migrate-operations"];
var bootstrapAdmin=args is ["--bootstrap-initial-admin"];
var builder = WebApplication.CreateBuilder(migrateIdentity || migrateOperations || bootstrapAdmin ? [] : args);
if (await DatabaseCommands.TryRunAsync(builder, migrateIdentity, migrateOperations, bootstrapAdmin)) return;
if(!builder.Configuration.GetValue<bool>("LocalSso:Enabled")) LocalSmsSettings.Load(builder);
if(builder.Configuration.GetValue<bool>("LocalSso:Enabled") && (!builder.Environment.IsDevelopment() || !builder.Configuration.GetValue<bool>("LocalAcceptance:Enabled") || builder.Configuration["LocalAcceptance:Provider"]!="SQLite"))
    throw new InvalidOperationException("Central SSO is an isolated SQLite acceptance profile only.");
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
var sandboxAuthentication=localAcceptanceAuthentication??SandboxAuthenticationConfiguration.Configure(builder.Configuration,builder.Environment);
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
var sandboxPayments = builder.Services.AddOperationsPersistence(builder.Configuration, builder.Environment);
if(sandboxAuthentication is not null)builder.Services.AddSingleton(sandboxAuthentication);
builder.Services.AddPerTimeRuntime(builder.Configuration);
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
    SandboxAuthenticationConfiguration.IsDedicatedDatabase(app.Configuration.GetConnectionString("PerTime"));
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
app.MapPerTimeEndpoints(sandboxPayments);
app.Run();
