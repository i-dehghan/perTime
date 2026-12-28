namespace PerTime.Api;

public static class EndpointRegistration
{
    public static void MapPerTimeEndpoints(this WebApplication app, bool sandboxPayments)
    {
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
    }
}
