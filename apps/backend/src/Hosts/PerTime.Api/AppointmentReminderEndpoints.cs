using PerTime.Api;
using PerTime.Operations;
using PerTime.Operations.Postgres;
using System.Security.Claims;

internal static class AppointmentReminderEndpoints
{
    internal static void MapAppointmentReminderEndpoints(this WebApplication app)
    {
        var push=app.MapGroup("/api/v1/operations/customer/push").WithTags("Web push").RequireAuthorization(p=>p.RequireRole("customer"));
        push.MapGet("/configuration",(HttpContext http)=>{
            var settings=http.RequestServices.GetService<AppointmentPushSettings>();
            return Results.Ok(new {enabled=settings is not null,publicKey=settings?.PublicKey});
        });
        push.MapPost("/subscribe",async (PushDestination destination,HttpContext http,CancellationToken ct)=>{
            if(!AccountAuthentication.IsWriteRequest(http))return Results.StatusCode(403);
            if(http.RequestServices.GetService<AppointmentPushSettings>() is null)return Results.StatusCode(503);
            if(!Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier),out var account)||http.RequestServices.GetService<AppointmentPushStore>() is not {} store)return Results.StatusCode(503);
            return (await store.SubscribeAsync(account,destination,ct)) switch
            {
                BookingOutcome.Saved=>Results.NoContent(), BookingOutcome.Conflict=>Results.Conflict(), _=>Results.BadRequest()
            };
        }).RequireRateLimiting("push-subscription");
        push.MapPost("/unsubscribe",async (PushUnsubscribe input,HttpContext http,CancellationToken ct)=>{
            if(!AccountAuthentication.IsWriteRequest(http))return Results.StatusCode(403);
            if(!Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier),out var account)||http.RequestServices.GetService<AppointmentPushStore>() is not {} store)return Results.StatusCode(503);
            await store.RevokeAsync(account,input.Endpoint,ct);return Results.NoContent();
        }).RequireRateLimiting("push-subscription");
        var group=app.MapGroup("/api/v1/operations/customer/businesses/{businessId:guid}/bookings/{bookingId:guid}/reminder")
            .WithTags("Appointment reminders").RequireAuthorization(p=>p.RequireRole("customer"));
        group.MapGet("",async (Guid businessId,Guid bookingId,HttpContext http,CancellationToken ct)=>{
            if(!TryResolve(http,out var account,out var store))return Results.StatusCode(503);
            var preference=await store!.ReadAsync(account,businessId,bookingId,ct);return preference is null?Results.NotFound():Results.Ok(preference);
        });
        group.MapPost("",async (Guid businessId,Guid bookingId,AppointmentReminderPreference input,HttpContext http,CancellationToken ct)=>{
            if(!AccountAuthentication.IsWriteRequest(http))return Results.StatusCode(403);
            if(!TryResolve(http,out var account,out var store))return Results.StatusCode(503);
            return (await store!.SaveAsync(account,businessId,bookingId,input,ct)) switch
            {
                BookingOutcome.Saved=>Results.NoContent(), BookingOutcome.NotFound=>Results.NotFound(),
                BookingOutcome.Conflict=>Results.Conflict(), _=>Results.BadRequest()
            };
        });
    }
    private sealed record PushUnsubscribe(string Endpoint);
    private static bool TryResolve(HttpContext http,out Guid account,out AppointmentReminderStore? store)
    {
        store=http.RequestServices.GetService<AppointmentReminderStore>();
        return Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier),out account)&&store is not null;
    }
}
