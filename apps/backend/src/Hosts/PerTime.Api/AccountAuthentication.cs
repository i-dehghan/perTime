using PerTime.Operations;
using PerTime.Operations.Bookings.Application;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PerTime.Identity;
using PerTime.Identity.Postgres;
using PerTime.Operations.Postgres;

namespace PerTime.Api;

public static class AccountAuthentication
{
    internal const string Scheme = "PerTimeSession";
    internal const string LegacyCookie = "__Host-pertime-session";
    internal const string PanelHeader = "X-PerTime-Panel";
    private static readonly string[] Roles = ["customer", "provider", "admin"];

    internal static string RoleCookie(string role) => LegacyCookie + "-" + role;

    internal static SessionCookie? SelectCookie(HttpRequest request)
    {
        if (request.Headers.TryGetValue(PanelHeader, out var panel))
        {
            if (panel.Count != 1 || panel[0] is not ("customer" or "provider" or "admin")) return null;
            var role = panel[0]!;
            var name = RoleCookie(role);
            if (request.Cookies.TryGetValue(name, out var token)) return new(name, token, role);
            return request.Cookies.TryGetValue(LegacyCookie, out var legacy) ? new(LegacyCookie, legacy, role) : null;
        }

        // Headerless browser requests (including protected photos) can use their
        // role-scoped endpoint. Authorization still enforces the validated role.
        if (request.Path.StartsWithSegments("/api/v1/operations", out var suffix))
        {
            var role = suffix.Value?.Split('/', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.ToLowerInvariant();
            if (role is "customer" or "provider" or "admin")
            {
                var name = RoleCookie(role);
                if (request.Cookies.TryGetValue(name, out var token)) return new(name, token, role);
                if (request.Cookies.TryGetValue(LegacyCookie, out var fallback) &&
                    Roles.Any(candidate => request.Cookies.ContainsKey(RoleCookie(candidate))))
                    return new(LegacyCookie, fallback, role);
            }
        }

        // A browser WebSocket does not expose custom headers. Its fixed route
        // selects only the corresponding role cookie; session validation and
        // endpoint authorization still have to prove that role.
        if (request.Path.Value is "/api/v1/realtime/customer" or "/api/v1/realtime/provider")
        {
            var role=request.Path.Value!.EndsWith("/customer",StringComparison.Ordinal)?"customer":"provider";
            var name=RoleCookie(role);
            return request.Cookies.TryGetValue(name,out var token)?new(name,token,role):null;
        }

        // Preserve unambiguous single-cookie clients, never guess which panel
        // to use for identity operations when a browser holds multiple cookies.
        SessionCookie? selected = request.Cookies.TryGetValue(LegacyCookie, out var legacyToken)
            ? new(LegacyCookie, legacyToken, null) : null;
        foreach (var role in Roles)
        {
            var name = RoleCookie(role);
            if (!request.Cookies.TryGetValue(name, out var token)) continue;
            if (selected is not null) return null;
            selected = new(name, token, role);
        }
        return selected;
    }

    internal sealed record SessionCookie(string Name, string Value, string? Role);
    internal const string RequestHeader = "X-PerTime-Identity";

    public static void AddAccountAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddAuthentication(Scheme).AddScheme<AuthenticationSchemeOptions, SessionAuthenticationHandler>(Scheme, _ => { });
        services.AddAuthorization();
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy("otp-request", context => SourceLimit(context, 10));
            options.AddPolicy("otp-verify", context => SourceLimit(context, 30));
            options.AddPolicy("sandbox-admin-login", context => SourceLimit(context, 10));
            options.AddPolicy("check-in", context => SourceLimit(context, 30));
            options.AddPolicy("membership-invite", context => SourceLimit(context, 30));
            options.AddPolicy("push-subscription", context => SourceLimit(context, 20));
        });
        var pushEnabled=configuration.GetValue<bool>("WebPush:Enabled");
        var otpEnabled=configuration.GetValue<bool>("Kavenegar:OtpEnabled");
        var reminderEnabled=configuration.GetValue<bool>("Kavenegar:ReminderEnabled");
        var reconciliationEnabled=configuration.GetValue<bool>("Kavenegar:ReconciliationEnabled");
        if(otpEnabled&&string.IsNullOrWhiteSpace(configuration["Identity:OtpKey"]))
            throw new InvalidOperationException("Enabled OTP delivery requires the Identity OTP key.");
        if (configuration.GetConnectionString("PerTime") is not { Length: > 0 } connection)
        {
            if(otpEnabled||reminderEnabled||reconciliationEnabled||pushEnabled)throw new InvalidOperationException("Enabled external delivery requires PostgreSQL.");
            return;
        }

        services.AddDbContextFactory<IdentityDbContext>(options => options.UseNpgsql(connection));
        services.AddScoped<AccountSessions>();
        services.AddScoped<IAccountSessions>(sp => sp.GetRequiredService<AccountSessions>());
        services.AddScoped<CustomerAccounts>();
        services.AddScoped<ICustomerAccounts>(sp => sp.GetRequiredService<CustomerAccounts>());
        services.AddScoped<TenantScope>();
        services.AddScoped<IAccountDirectory,AccountDirectory>();
        services.AddScoped<VerifiedAccountAccess>();
        services.AddScoped<IOperationsReadQueries,OperationsReadQueries>();
        services.AddScoped<IBusinessDiscoveryQueries,BusinessDiscoveryQueries>();
        services.AddScoped<INotificationInbox,NotificationInbox>();
        services.AddScoped<IRecentBookingReadStoreFactory,RecentBookingReadStoreFactory>();
        services.AddScoped<RecentCustomerBookingQuery>();
        // The application command publishes only a committed change. Tests/tools may
        // deliberately omit an observer, without changing durable transaction semantics.
        services.AddScoped(sp=>new BookingCommands(sp.GetRequiredService<IBookingEngine>(),sp.GetService<IBookingChangePublisher>()??sp.GetService<BookingRealtimeBus>()));
        services.AddScoped<SavedBusinessPreferences>();
        services.AddScoped<ISavedBusinessPreferences>(sp => sp.GetRequiredService<SavedBusinessPreferences>());
        services.AddScoped<RecurringDueQueries>();
        services.AddScoped<IRecurringDueQueries>(sp => sp.GetRequiredService<RecurringDueQueries>());
        services.AddScoped<RecurringDueWrites>();
        services.AddScoped<IRecurringDueWrites>(sp => sp.GetRequiredService<RecurringDueWrites>());
        services.AddScoped<InternalReminderGenerator>();
        services.AddScoped<IInternalReminderGenerator>(sp => sp.GetRequiredService<InternalReminderGenerator>());
        services.AddScoped<AppointmentReminderStore>();
        services.AddScoped<IAppointmentReminderStore>(sp => sp.GetRequiredService<AppointmentReminderStore>());
        if(configuration.GetValue("Operations:AppointmentReminderWorkerEnabled",true))services.AddHostedService<AppointmentReminderWorker>();
        services.AddScoped<AppointmentPushStore>();
        services.AddScoped<IAppointmentPushStore>(sp => sp.GetRequiredService<AppointmentPushStore>());
        if(pushEnabled)
        {
            if(SandboxAuthentication.IsDedicatedDatabase(connection))throw new InvalidOperationException("Real push is not allowed against an isolated sandbox database.");
            var publicKey=configuration["WebPush:PublicKey"]??"";var privateKey=configuration["WebPush:PrivateKey"]??"";var subject=configuration["WebPush:Subject"]??"";
            var interval=configuration.GetValue<int?>("WebPush:PollSeconds");
            if(interval is null or <30 or >86400||!DateTimeOffset.TryParse(configuration["WebPush:CutoverUtc"],System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out var cutover)||cutover.Offset!=TimeSpan.Zero)
                throw new InvalidOperationException("Enabled push requires approved VAPID configuration, UTC cutover and polling interval.");
            try{_ = WebPushEncoding.Vapid("https://fcm.googleapis.com/configuration-check",publicKey,privateKey,subject,DateTimeOffset.UtcNow);}
            catch(Exception e) when(e is ArgumentException or FormatException or System.Security.Cryptography.CryptographicException){throw new InvalidOperationException("Invalid web push VAPID configuration.");}
            services.AddSingleton(new AppointmentPushSettings(publicKey,privateKey,subject,cutover,interval.Value));
            services.AddHostedService<AppointmentPushWorker>();
        }
        services.AddScoped<BookingEngine>();
        services.AddScoped<IBookingEngine>(sp => sp.GetRequiredService<BookingEngine>());
        services.AddScoped<BusinessSchedule>();
        services.AddScoped<IBusinessSchedule>(sp => sp.GetRequiredService<BusinessSchedule>());
        services.AddScoped<CheckInTokens>();
        services.AddScoped<ICheckInTokens>(sp => sp.GetRequiredService<CheckInTokens>());
        services.AddScoped<Subscriptions>();
        services.AddScoped<ISubscriptions>(sp => sp.GetRequiredService<Subscriptions>());
        services.AddScoped<SmsWallet>();
        services.AddScoped<ISmsWallet>(sp => sp.GetRequiredService<SmsWallet>());
        services.AddScoped<SmsOutbox>();
        services.AddScoped<ISmsOutbox>(sp => sp.GetRequiredService<SmsOutbox>());
        services.AddScoped<SmsTariffs>();
        services.AddScoped<ISmsTariffs>(sp => sp.GetRequiredService<SmsTariffs>());
        services.AddScoped<PaymentSettlement>();
        services.AddScoped<IPaymentSettlement>(sp => sp.GetRequiredService<PaymentSettlement>());
        services.AddScoped<CustomerConsent>();
        services.AddScoped<ICustomerConsent>(sp => sp.GetRequiredService<CustomerConsent>());
        services.AddScoped<MembershipInvitationTokens>();
        services.AddScoped<IMembershipInvitationTokens>(sp => sp.GetRequiredService<MembershipInvitationTokens>());
        services.AddScoped<SupportTickets>();
        services.AddScoped<ISupportTickets>(sp => sp.GetRequiredService<SupportTickets>());
        services.AddScoped<AdminReports>();
        services.AddScoped<IAdminReports>(sp => sp.GetRequiredService<AdminReports>());
        services.AddScoped<AdminFinancialReports>();
        services.AddScoped<IAdminFinancialReports>(sp => sp.GetRequiredService<AdminFinancialReports>());
        services.AddScoped<AdminBusinesses>();
        services.AddScoped<IAdminBusinesses>(sp => sp.GetRequiredService<AdminBusinesses>());
        services.AddScoped<AdminCatalog>();
        services.AddScoped<IAdminCatalog>(sp => sp.GetRequiredService<AdminCatalog>());
        services.AddScoped<ProviderBusinesses>();
        services.AddScoped<IProviderBusinesses>(sp => sp.GetRequiredService<ProviderBusinesses>());
        services.AddScoped<BusinessPhotos>();
        services.AddScoped<IBusinessPhotos>(sp => sp.GetRequiredService<BusinessPhotos>());
        services.AddScoped<ProviderVisits>();
        services.AddScoped<IProviderVisits>(sp => sp.GetRequiredService<ProviderVisits>());
        services.AddScoped<CapacityAlerts>();
        services.AddScoped<ICapacityAlerts>(sp => sp.GetRequiredService<CapacityAlerts>());
        if (configuration.GetValue<bool>("Operations:InternalReminderWorkerEnabled"))
        {
            services.AddSingleton<ReminderWorkerMetrics>();
            services.AddHostedService<InternalReminderWorker>();
        }
        if(reminderEnabled)
        {
            var apiKey=configuration["Kavenegar:ApiKey"];
            var sender=configuration["Kavenegar:Sender"];
            var cutoverText=configuration["Kavenegar:ReminderCutoverUtc"];
            var interval=configuration.GetValue<int?>("Kavenegar:ReminderPollSeconds");
            if(string.IsNullOrWhiteSpace(apiKey)||apiKey.Length>256||!apiKey.All(char.IsAsciiLetterOrDigit)||string.IsNullOrWhiteSpace(sender)||
               !DateTimeOffset.TryParse(cutoverText,System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out var cutover)||
               cutover.Offset!=TimeSpan.Zero||interval is null or <30 or >86400)
                throw new InvalidOperationException("Enabled SMS reminders require approved sender, secret, cutover and polling interval.");
            services.AddSingleton(new SmsDispatchSettings(cutover,interval.Value));
            services.AddSingleton<IReminderSmsDelivery>(_=>new KavenegarSms(CreateSmsClient(),apiKey,"",sender));
            services.AddHostedService<SmsDispatchWorker>();
        }
        if(reconciliationEnabled)
        {
            var apiKey=configuration["Kavenegar:ApiKey"];
            var cutoverText=configuration["Kavenegar:ReminderCutoverUtc"];
            var interval=configuration.GetValue<int?>("Kavenegar:ReconciliationPollSeconds");
            if(string.IsNullOrWhiteSpace(apiKey)||apiKey.Length>256||!apiKey.All(char.IsAsciiLetterOrDigit)||
                !DateTimeOffset.TryParse(cutoverText,System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out var cutover)||
                cutover.Offset!=TimeSpan.Zero||interval is null or <60 or >1800)
                throw new InvalidOperationException("Enabled SMS reconciliation requires approved secret, cutover and polling interval.");
            services.AddSingleton(new SmsReconciliationSettings(cutover,interval.Value));
            services.AddSingleton<ISmsStatusLookup>(_=>new KavenegarSms(CreateSmsClient(),apiKey,"",null));
            services.AddHostedService<SmsReconciliationWorker>();
        }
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

    private static HttpClient CreateSmsClient()=>new(new SocketsHttpHandler{AllowAutoRedirect=false,UseCookies=false,
        PooledConnectionLifetime=TimeSpan.FromMinutes(5),ConnectTimeout=TimeSpan.FromSeconds(10),
        ActivityHeadersPropagator=null}){Timeout=TimeSpan.FromSeconds(20)};

    private static RateLimitPartition<string> SourceLimit(HttpContext context, int permitLimit) =>
        RateLimitPartition.GetSlidingWindowLimiter(context.Connection.RemoteIpAddress?.MapToIPv6().ToString() ?? "unknown",
            _ => new SlidingWindowRateLimiterOptions
            {
                PermitLimit = permitLimit,
                Window = TimeSpan.FromMinutes(1),
                SegmentsPerWindow = 6,
                QueueLimit = 0
            });

    internal static bool IsWriteRequest(HttpContext context) =>
        context.Request.IsHttps && context.Request.Headers.TryGetValue(RequestHeader, out var value)
        && value.Count == 1 && value[0] == "1";

    // A role selector is optional for existing API clients; when a panel supplies
    // one (or its edge pins one), do not issue a session for a different role.
    internal static bool MatchesPanel(HttpContext context, string role) =>
        !context.Request.Headers.TryGetValue(PanelHeader, out var panel) ||
        (panel.Count == 1 && string.Equals(panel[0], role, StringComparison.Ordinal));

    internal static CookieOptions CookieOptions(DateTimeOffset expires) => new()
    {
        Secure = true, HttpOnly = true, SameSite = SameSiteMode.Strict, Path = "/",
        Expires = expires, IsEssential = true
    };
}

internal sealed class SessionAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.IsHttps || AccountAuthentication.SelectCookie(Request) is not { } cookie ||
            (Context.RequestServices.GetService<SandboxAuthentication>() is not null && !SandboxAuthentication.IsLocalRequest(Context)))
            return AuthenticateResult.NoResult();
        var sessions = Context.RequestServices.GetService<IAccountSessions>();
        if (sessions is null) return AuthenticateResult.NoResult();
        var session = await sessions.ValidateAsync(cookie.Value, Context.RequestAborted);
        if (session is null || (cookie.Role is not null && session.Role != cookie.Role))
            return AuthenticateResult.Fail("Invalid or expired session.");
        Context.Features.Set(cookie);
        var identity = new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, session.AccountId.ToString()),
            new Claim(ClaimTypes.Role, session.Role),
            new Claim("sid", session.SessionId.ToString())
        ], Scheme.Name);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name));
    }
}
