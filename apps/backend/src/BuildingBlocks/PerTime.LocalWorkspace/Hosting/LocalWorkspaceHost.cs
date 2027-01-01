using Microsoft.AspNetCore.RateLimiting;
using PerTime.Api;
using PerTime.Operations.LocalAcceptance;
using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

public static class LocalWorkspaceHost
{
    public static async Task RunAsync(WebApplicationBuilder builder, bool acceptanceMode=false)
    {
        if (!builder.Environment.IsDevelopment()) throw new InvalidOperationException("Local workspace requires Development.");
        if (acceptanceMode && new[]{"Kavenegar:ReminderEnabled","Kavenegar:ReconciliationEnabled","WebPush:Enabled"}.Any(flag=>builder.Configuration.GetValue<bool>(flag)))
            throw new InvalidOperationException("SQLite acceptance requires external reminder and reconciliation disabled.");
        if (!acceptanceMode) builder.WebHost.UseUrls("http://127.0.0.1:5080");
        #if LOCAL_ACCEPTANCE
        WorkspaceCentralSso? central=null;
        if(builder.Configuration.GetValue<bool>("LocalSso:Enabled"))
        {
            if(!acceptanceMode || builder.Configuration.GetValue<bool>("Kavenegar:OtpEnabled") || builder.Configuration.GetValue<bool>("LocalAcceptance:TestOtpEnabled") || string.IsNullOrWhiteSpace(builder.Configuration["LocalAcceptance:StateDirectory"]))
                throw new InvalidOperationException("Central SSO requires an explicit isolated SQLite state directory and local OTP disabled.");
            central=new WorkspaceCentralSso(builder.Configuration);
            builder.Services.AddSingleton(central);
            builder.Services.AddSingleton<ILocalRealtimeSessionValidator>(central);
            builder.Logging.AddFilter("Microsoft.AspNetCore",LogLevel.Warning);
        }
#endif
        var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PerTime");
        // Preserve the original local database when upgrading; fresh installs use the workspace path.
        var existing = Path.Combine(root,"demo","pertime-demo.db");
        var folder = acceptanceMode ? (builder.Configuration["LocalAcceptance:StateDirectory"] ?? Path.Combine(root,"Acceptance","sqlite")) : Path.Combine(root,"workspace");
        Directory.CreateDirectory(folder);
        var databasePath = !acceptanceMode && File.Exists(existing) ? existing : Path.Combine(folder,"pertime.db");
        #if LOCAL_ACCEPTANCE
        if(central is not null && File.Exists(databasePath))throw new InvalidOperationException("Central SSO presentation requires a fresh dedicated fixture database.");
#endif
        builder.Services.AddDbContext<WorkspaceDb>(o => o.UseSqlite(new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder { DataSource = databasePath }.ToString()));
        builder.Services.AddScoped<ILocalBookingOperations,WorkspaceBookingStore>();
        builder.Services.AddScoped<ILocalBookingChangePublisher,WorkspaceBookingChangePublisher>();
        builder.Services.AddScoped<LocalBookingCommands>();
        builder.Services.AddProblemDetails();
        builder.Services.AddHostedService<WorkspaceAppointmentReminderWorker>();
        void ConfigureCookie(CookieAuthenticationOptions o, string name, bool local)
        {
            o.Cookie.Name = name; o.Cookie.HttpOnly = true; o.Cookie.SameSite = SameSiteMode.Strict;
            if(local){o.Cookie.SecurePolicy=CookieSecurePolicy.Always;o.Cookie.Path="/";}
            o.ExpireTimeSpan = TimeSpan.FromHours(local?24:4); o.SlidingExpiration = false;
            o.Events.OnRedirectToLogin = c => { c.Response.StatusCode = 401; return Task.CompletedTask; };
            o.Events.OnRedirectToAccessDenied = c => { c.Response.StatusCode = 403; return Task.CompletedTask; };
#if LOCAL_ACCEPTANCE
            if(central is not null) o.Events.OnValidatePrincipal=async c=>{if(c.Principal is null || !await central.IsValid(c.Principal,c.HttpContext.RequestAborted))c.RejectPrincipal();};
#endif
        }
#if LOCAL_ACCEPTANCE
        if(acceptanceMode)
        {
            var auth=builder.Services.AddAuthentication(WorkspaceIdentity.SessionSelector)
                .AddPolicyScheme(WorkspaceIdentity.SessionSelector,null,o=>o.ForwardDefaultSelector=WorkspaceIdentity.SelectScheme);
            foreach(var role in WorkspaceIdentity.Roles.Append("invalid"))
                auth.AddCookie(WorkspaceIdentity.Scheme(role),o=>ConfigureCookie(o,WorkspaceIdentity.CookieName(role),true));
            if(central is not null)auth.AddOpenIdConnect(WorkspaceCentralSso.Scheme,central.Configure);
            var live=builder.Configuration.GetValue<bool>("Kavenegar:OtpEnabled");
            var fixture=builder.Configuration.GetValue<bool>("LocalAcceptance:TestOtpEnabled");
            if(live&&fixture)throw new InvalidOperationException("Real and fixture OTP cannot coexist.");
            byte[]? signingKey=null;
            if(live)
            {
                try{signingKey=Convert.FromBase64String(builder.Configuration["Identity:OtpKey"]??"");}
                catch(FormatException){throw new InvalidOperationException("Identity OTP key must be Base64 encoded.");}
                if(signingKey.Length<32)throw new InvalidOperationException("Identity OTP key requires at least 32 bytes.");
            }
            builder.Services.AddSingleton(new WorkspaceIdentity.Challenges(live,signingKey));
            if(live)
            {
                PerTime.Api.LocalSmsSettings.Validate(builder.Configuration);
                builder.Services.AddSingleton<PerTime.Identity.IOtpDelivery>(_=>PerTime.Api.LocalSmsSettings.CreateDelivery(builder.Configuration));
                builder.Services.AddRateLimiter(options=>{
                    options.RejectionStatusCode=429;
                    options.AddFixedWindowLimiter("local-otp-request", o=>{o.PermitLimit=10;o.Window=TimeSpan.FromMinutes(1);o.QueueLimit=0;});
                    options.AddFixedWindowLimiter("local-otp-verify", o=>{o.PermitLimit=30;o.Window=TimeSpan.FromMinutes(1);o.QueueLimit=0;});
                });
            }
        }
        else
#endif
            builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
                .AddCookie(o=>ConfigureCookie(o,"PerTime.Session",false));
        builder.Services.AddAuthorization();
        builder.Services.AddSingleton<BookingRealtimeBus>();
        var app = builder.Build();
        app.UseExceptionHandler();
        app.UseWebSockets(new WebSocketOptions { KeepAliveInterval=TimeSpan.FromSeconds(20) });
        app.Use(async (ctx, next) => {
            if ((acceptanceMode && !PerTime.Api.SandboxAuthentication.IsLocalRequest(ctx)) || ctx.Connection.RemoteIpAddress is not { } ip || !IPAddress.IsLoopback(ip.IsIPv4MappedToIPv6?ip.MapToIPv4():ip) || ctx.Request.Host.Host is not ("localhost" or "127.0.0.1" or "[::1]" or "::1")) { ctx.Response.StatusCode = 403; return; }
            if (ctx.Request.Path.StartsWithSegments("/api")) {
                ctx.Response.Headers.CacheControl = "no-store";
                // HTTP/2 WebSocket handshakes use extended CONNECT, not GET.
                // Exempt only a recognized read-only realtime handshake; all writes retain their header guard.
                var realtimeHandshake=ctx.Request.Method=="CONNECT" && ctx.WebSockets.IsWebSocketRequest &&
                    ctx.Request.Path.Value is "/api/v1/realtime/customer" or "/api/v1/realtime/provider";
                if (!HttpMethods.IsGet(ctx.Request.Method) && !realtimeHandshake && ctx.Request.Headers[ctx.Request.Path.StartsWithSegments("/api/v1/identity")?"X-PerTime-Identity":"X-PerTime-Workspace"] != "1") { ctx.Response.StatusCode = 403; return; }
            }
            await next();
        });
        await using (var scope = app.Services.CreateAsyncScope()) {
            var db = scope.ServiceProvider.GetRequiredService<WorkspaceDb>();
            await db.Database.EnsureCreatedAsync();
            await WorkspaceCatalog.Initialize(db);
            await WorkspacePhotos.Initialize(db);
            await WorkspaceSchedules.Initialize(db);
            await WorkspaceBookingStore.Initialize(db);
            await WorkspaceNotifications.Initialize(db);
            await WorkspaceAppointmentReminders.Initialize(db);
            await WorkspaceAdministration.Initialize(db);
            await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS DemoPreferences (Id INTEGER PRIMARY KEY, Weekdays INTEGER NOT NULL, Enabled INTEGER NOT NULL)");
#if LOCAL_ACCEPTANCE
            if(acceptanceMode)
            {
                var nativeVersion=await db.Database.SqlQueryRaw<string>("SELECT sqlite_version() AS Value").SingleAsync();
                if(!Version.TryParse(nativeVersion,out var version)||version<new Version(3,50,2))
                    throw new InvalidOperationException("The SQLite acceptance host requires SQLite 3.50.2 or newer.");
                await WorkspaceIdentity.InitializeAsync(db);
                await WorkspaceConsent.Initialize(db);
                await WorkspaceCheckIn.Initialize(db);
                await WorkspaceMembershipInvitations.Initialize(db);
                await WorkspaceScenario.ImportAsync(db,Path.Combine(builder.Environment.ContentRootPath,WorkspaceScenario.FileName));
                if(builder.Configuration.GetValue("LocalAcceptance:ExpandedFixtures",true))
                    await WorkspaceExpandedFixtures.ImportAsync(db);
                Console.WriteLine($"SQLite local acceptance ready (native SQLite {nativeVersion}). No Docker required.");
            }
#endif
        }
        app.UseAuthentication(); app.UseAuthorization();
        if(acceptanceMode)app.MapBookingRealtime(localAcceptance:true);
        if(acceptanceMode&&builder.Configuration.GetValue<bool>("Kavenegar:OtpEnabled"))app.UseRateLimiter();
#if LOCAL_ACCEPTANCE
        if(acceptanceMode)WorkspaceIdentity.Map(app);
#endif
        var api = app.MapGroup("/api/v1/workspace");
        WorkspaceCatalog.Map(api);
        WorkspaceExplore.Map(api);
        WorkspacePhotos.Map(api);
        WorkspaceSchedules.Map(api);
        WorkspaceBookings.Map(api);
        WorkspaceRecentBookings.Map(api);
        WorkspaceNotifications.Map(api);
        WorkspaceAppointmentReminders.Map(api);
        WorkspaceAdministration.Map(api);
        if(acceptanceMode) WorkspaceConsent.Map(api);
        if(acceptanceMode) WorkspaceCheckIn.Map(api);
        if(acceptanceMode) WorkspaceMembershipInvitations.Map(api);
        if(!acceptanceMode) api.MapPost("/login/{role}", async Task<IResult> (string role, HttpContext ctx) => {
            if (role is not ("customer" or "provider" or "admin")) return Results.BadRequest();
            var identity = new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, role + "-demo"), new Claim(ClaimTypes.Role, role) }, CookieAuthenticationDefaults.AuthenticationScheme);
            await ctx.SignInAsync(new ClaimsPrincipal(identity));
            return Results.Ok(new { role, workspace = true });
        });
        api.MapGet("/me", (ClaimsPrincipal user) => Results.Ok(new { id = user.FindFirstValue(ClaimTypes.NameIdentifier), role = user.FindFirstValue(ClaimTypes.Role), displayName=user.FindFirstValue(ClaimTypes.Name), maskedMobile=WorkspaceIdentity.MaskedMobile(user) })).RequireAuthorization();
        api.MapPost("/logout", async (HttpContext ctx) => { await ctx.SignOutAsync(); return Results.NoContent(); }).RequireAuthorization();
        if(!acceptanceMode) api.MapGet("/visits", async (WorkspaceDb db, CancellationToken ct) => {
            var preference = await db.Preferences.FindAsync(new object[] { 1 }, ct);
            var visits = await db.Visits.AsNoTracking().OrderByDescending(x => x.Date).ToListAsync(ct);
            return visits.Select(x => new { x.Id, x.Service, x.Date, x.IntervalDays, x.NextDue, suggestedDue = WorkspaceSchedule.Suggest(x.NextDue, preference?.Weekdays ?? 0), remindersEnabled = preference?.Enabled ?? true });
        }).RequireAuthorization(p => p.RequireRole("customer", "provider", "admin"));
        if(!acceptanceMode) api.MapPost("/visits", async Task<IResult> (VisitInput input, WorkspaceDb db, CancellationToken ct) => {
            if (string.IsNullOrWhiteSpace(input.Service) || input.Service.Length > 120 || input.IntervalDays is < 1 or > 3650 || input.Date.Year is < 2000 or > 2090) return Results.BadRequest();
            var visit = new WorkspaceVisit { Service = input.Service.Trim(), Date = input.Date, IntervalDays = input.IntervalDays, NextDue = input.Date.AddDays(input.IntervalDays) };
            db.Visits.Add(visit); await db.SaveChangesAsync(ct);
            return Results.Ok(new { visit.Id, visit.NextDue });
        }).RequireAuthorization(p => p.RequireRole("provider"));
        if(!acceptanceMode) api.MapGet("/preference", async (WorkspaceDb db, CancellationToken ct) => {
            var p = await db.Preferences.FindAsync(new object[] { 1 }, ct);
            return Results.Ok(new { weekdays = p?.Weekdays ?? 0, enabled = p?.Enabled ?? true });
        }).RequireAuthorization(p => p.RequireRole("customer", "provider", "admin"));
        if(!acceptanceMode) api.MapPut("/preference", async Task<IResult> (PreferenceInput input, WorkspaceDb db, CancellationToken ct) => {
            if (input.Weekdays is < 0 or > 127) return Results.ValidationProblem(new Dictionary<string, string[]> { ["weekdays"] = ["Invalid weekday mask."] });
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoPreferences (Id, Weekdays, Enabled) VALUES (1, {input.Weekdays}, {input.Enabled}) ON CONFLICT(Id) DO UPDATE SET Weekdays=excluded.Weekdays, Enabled=excluded.Enabled", ct);
            return Results.NoContent();
        }).RequireAuthorization(p => p.RequireRole("customer"));
        app.MapGet("/api/v1/status", () => Results.Ok(new { ready = true, workspace = true, localAcceptance = acceptanceMode }));
        app.MapGet("/health/live", () => Results.Ok());
        app.MapGet("/health/ready", () => Results.Ok());
        var preview = builder.Configuration["Preview:WebRoot"];
        if (!string.IsNullOrWhiteSpace(preview) && Directory.Exists(Path.GetFullPath(preview))) {
            var files = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(Path.GetFullPath(preview));
            app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = files });
            app.UseStaticFiles(new StaticFileOptions { FileProvider = files });
            app.MapFallback(async ctx => { if (ctx.Request.Path.StartsWithSegments("/api")) { ctx.Response.StatusCode = 404; return; } ctx.Response.ContentType = "text/html; charset=utf-8"; await ctx.Response.SendFileAsync(Path.Combine(Path.GetFullPath(preview), "index.html")); });
        }
        await app.RunAsync();
    }
}
internal sealed class WorkspaceDb(DbContextOptions<WorkspaceDb> options) : DbContext(options)
{
    public DbSet<WorkspaceVisit> Visits => Set<WorkspaceVisit>();
    public DbSet<WorkspacePreference> Preferences => Set<WorkspacePreference>();
}
internal sealed class WorkspaceVisit
{
    public int Id { get; set; }
    public string Service { get; set; } = "";
    public DateOnly Date { get; set; }
    public int IntervalDays { get; set; }
    public DateOnly NextDue { get; set; }
}
internal sealed record VisitInput(string Service, DateOnly Date, int IntervalDays);

internal sealed class WorkspacePreference
{
    public int Id { get; set; }
    public int Weekdays { get; set; }
    public bool Enabled { get; set; }
}
internal sealed record PreferenceInput(int Weekdays, bool Enabled);
internal static class WorkspaceSchedule
{
    public static DateOnly Suggest(DateOnly baseline, int weekdays)
    {
        if (weekdays == 0) return baseline;
        for (var i = 0; i < 7; i++)
        {
            var candidate = baseline.AddDays(i);
            if ((weekdays & (1 << (int)candidate.DayOfWeek)) != 0) return candidate;
        }
        return baseline;
    }
}
