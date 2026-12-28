using Microsoft.Extensions.DependencyInjection;
using PerTime.Operations.Bookings.Application;
using PerTime.Operations;

namespace PerTime.Operations.Postgres;

public static class OperationsRegistration
{
    public static void AddOperationsAdapters(this IServiceCollection services)
    {
        AddAccounts(services);
        AddBusinesses(services);
        AddBookings(services);
        AddVisits(services);
        AddRelationships(services);
        AddNotifications(services);
        AddCommerce(services);
        AddSupport(services);
        AddAdministration(services);
        AddCatalog(services);
    }

    private static void AddAccounts(IServiceCollection services)
    {
        services.AddScoped<AccountSessions>();
        services.AddScoped<IAccountSessions>(sp => sp.GetRequiredService<AccountSessions>());
        services.AddScoped<CustomerAccounts>();
        services.AddScoped<ICustomerAccounts>(sp => sp.GetRequiredService<CustomerAccounts>());
        services.AddScoped<TenantScope>();
        services.AddScoped<IAccountDirectory,AccountDirectory>();
    }

    private static void AddBusinesses(IServiceCollection services)
    {
        services.AddScoped<IOperationsReadQueries,OperationsReadQueries>();
        services.AddScoped<IBusinessDiscoveryQueries,BusinessDiscoveryQueries>();
        services.AddScoped<SavedBusinessPreferences>();
        services.AddScoped<ISavedBusinessPreferences>(sp => sp.GetRequiredService<SavedBusinessPreferences>());
        services.AddScoped<IAdminBusinesses>(sp => sp.GetRequiredService<AdminBusinesses>());
        services.AddScoped<AdminBusinesses>();
        services.AddScoped<ProviderBusinesses>();
        services.AddScoped<IProviderBusinesses>(sp => sp.GetRequiredService<ProviderBusinesses>());
        services.AddScoped<BusinessPhotos>();
        services.AddScoped<IBusinessPhotos>(sp => sp.GetRequiredService<BusinessPhotos>());
    }

    private static void AddBookings(IServiceCollection services)
    {
        services.AddScoped<IRecentBookingReadStoreFactory,RecentBookingReadStoreFactory>();
        services.AddScoped<BookingEngine>();
        services.AddScoped<IBookingEngine>(sp => sp.GetRequiredService<BookingEngine>());
        services.AddScoped<BusinessSchedule>();
        services.AddScoped<IBusinessSchedule>(sp => sp.GetRequiredService<BusinessSchedule>());
        services.AddScoped<CapacityAlerts>();
        services.AddScoped<ICapacityAlerts>(sp => sp.GetRequiredService<CapacityAlerts>());
    }

    private static void AddVisits(IServiceCollection services)
    {
        services.AddScoped<RecurringDueQueries>();
        services.AddScoped<IRecurringDueQueries>(sp => sp.GetRequiredService<RecurringDueQueries>());
        services.AddScoped<RecurringDueWrites>();
        services.AddScoped<IRecurringDueWrites>(sp => sp.GetRequiredService<RecurringDueWrites>());
        services.AddScoped<ProviderVisits>();
        services.AddScoped<IProviderVisits>(sp => sp.GetRequiredService<ProviderVisits>());
    }

    private static void AddRelationships(IServiceCollection services)
    {
        services.AddScoped<CheckInTokens>();
        services.AddScoped<ICheckInTokens>(sp => sp.GetRequiredService<CheckInTokens>());
        services.AddScoped<CustomerConsent>();
        services.AddScoped<ICustomerConsent>(sp => sp.GetRequiredService<CustomerConsent>());
        services.AddScoped<MembershipInvitationTokens>();
        services.AddScoped<IMembershipInvitationTokens>(sp => sp.GetRequiredService<MembershipInvitationTokens>());
    }

    private static void AddNotifications(IServiceCollection services)
    {
        services.AddScoped<INotificationInbox,NotificationInbox>();
        services.AddScoped<InternalReminderGenerator>();
        services.AddScoped<IInternalReminderGenerator>(sp => sp.GetRequiredService<InternalReminderGenerator>());
        services.AddScoped<AppointmentReminderStore>();
        services.AddScoped<IAppointmentReminderStore>(sp => sp.GetRequiredService<AppointmentReminderStore>());
        services.AddScoped<AppointmentPushStore>();
        services.AddScoped<IAppointmentPushStore>(sp => sp.GetRequiredService<AppointmentPushStore>());
        services.AddScoped<SmsOutbox>();
        services.AddScoped<ISmsOutbox>(sp => sp.GetRequiredService<SmsOutbox>());
    }

    private static void AddCommerce(IServiceCollection services)
    {
        services.AddScoped<Subscriptions>();
        services.AddScoped<ISubscriptions>(sp => sp.GetRequiredService<Subscriptions>());
        services.AddScoped<SmsWallet>();
        services.AddScoped<ISmsWallet>(sp => sp.GetRequiredService<SmsWallet>());
        services.AddScoped<SmsTariffs>();
        services.AddScoped<ISmsTariffs>(sp => sp.GetRequiredService<SmsTariffs>());
        services.AddScoped<PaymentSettlement>();
        services.AddScoped<IPaymentSettlement>(sp => sp.GetRequiredService<PaymentSettlement>());
        services.AddScoped<AdminFinancialReports>();
        services.AddScoped<IAdminFinancialReports>(sp => sp.GetRequiredService<AdminFinancialReports>());
    }

    private static void AddSupport(IServiceCollection services)
    {
        services.AddScoped<SupportTickets>();
        services.AddScoped<ISupportTickets>(sp => sp.GetRequiredService<SupportTickets>());
    }

    private static void AddAdministration(IServiceCollection services)
    {
        services.AddScoped<AdminReports>();
        services.AddScoped<IAdminReports>(sp => sp.GetRequiredService<AdminReports>());
        services.AddScoped<IPlatformReminderSettings,PlatformReminderSettings>();
    }

    private static void AddCatalog(IServiceCollection services)
    {
        services.AddScoped<AdminCatalog>();
        services.AddScoped<IAdminCatalog>(sp => sp.GetRequiredService<AdminCatalog>());
    }

}
