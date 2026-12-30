using PerTime.Operations;
using PerTime.Operations.Bookings.Application;
using PerTime.Operations.Postgres;

namespace PerTime.Api;

public static class RuntimeComposition
{
    public static void AddPerTimeRuntime(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddHttpAccountAuthentication();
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

        services.AddOperationsAdapters();
        services.AddScoped<VerifiedAccountAccess>();
        services.AddScoped<ConsentUseCases>();
        services.AddScoped<RelationshipQrUseCases>();
        services.AddScoped<NotificationInboxUseCases>();
        services.AddScoped<SupportUseCases>();
        services.AddScoped<VisitUseCases>();
        services.AddScoped<BusinessProfileCommands>();
        services.AddScoped<PlatformReminderUseCases>();
        services.AddScoped<AdministrationQueries>();
        services.AddScoped<CatalogCommands>();
        services.AddScoped<SubscriptionUseCases>();
        services.AddScoped<WalletUseCases>();
        services.AddScoped<ScheduleUseCases>();
        services.AddScoped<AppointmentReminderUseCases>();
        services.AddScoped<RecentCustomerBookingQuery>();
        // The application command publishes only a committed change. Tests/tools may
        // deliberately omit an observer, without changing durable transaction semantics.
        services.AddScoped(sp=>new BookingCommands(sp.GetRequiredService<IBookingEngine>(),sp.GetService<IBookingChangePublisher>()??sp.GetService<BookingRealtimeBus>()));
        services.AddReminderWorkers(configuration, connection, pushEnabled, reminderEnabled, reconciliationEnabled);
        services.AddIdentityInfrastructure(configuration, connection, otpEnabled);
    }
}
