using System.Security.Claims;
using PerTime.Operations.LocalAcceptance;

// Transport only. Actor scope comes from the authenticated local role principal;
// the SQLite adapter owns all reads, transactions and durable booking events.
internal static class WorkspaceBookings
{
    private static LocalBookingActor Actor(ClaimsPrincipal user) => new(
        user.FindFirstValue(ClaimTypes.NameIdentifier)!,WorkspaceIdentity.Mobile(user),
        WorkspaceIdentity.IsLegacy(user),WorkspaceConsent.IsLegacyProvider(user));

    private static IResult ToHttp<T>(LocalBookingResult<T> result)
    {
        return result.Outcome switch
        {
            LocalBookingOutcome.Ok=>Results.Ok(result.Value),
            LocalBookingOutcome.NoContent=>Results.NoContent(),
            LocalBookingOutcome.Forbidden=>Results.Forbid(),
            LocalBookingOutcome.NotFound=>Results.NotFound(),
            LocalBookingOutcome.Conflict=>Results.Conflict(),
            _=>Results.BadRequest()
        };
    }

    public static void Map(RouteGroupBuilder api)
    {
        api.MapGet("/customer/businesses/{id:int}/booking-options",async (int id,ClaimsPrincipal user,ILocalBookingOperations bookings,CancellationToken ct)=>
            ToHttp(await bookings.OptionsAsync(Actor(user),id,ct))).RequireAuthorization(p=>p.RequireRole("customer"));
        api.MapGet("/customer/businesses/{id:int}/booking-availability",async (int id,DateOnly date,int? exclude,bool? slots,int? serviceId,ClaimsPrincipal user,ILocalBookingOperations bookings,CancellationToken ct)=>
            ToHttp(await bookings.AvailabilityAsync(Actor(user),id,date,exclude,slots,serviceId,ct))).RequireAuthorization(p=>p.RequireRole("customer"));
        api.MapGet("/customer/bookings",async (ClaimsPrincipal user,ILocalBookingOperations bookings,CancellationToken ct)=>
            ToHttp(await bookings.CustomerBookingsAsync(Actor(user),ct))).RequireAuthorization(p=>p.RequireRole("customer"));
        api.MapPost("/customer/bookings",async (LocalBookingInput input,ClaimsPrincipal user,LocalBookingCommands bookings,CancellationToken ct)=>
            ToHttp(await bookings.CreateAsync(Actor(user),input,ct))).RequireAuthorization(p=>p.RequireRole("customer"));
        api.MapPost("/customer/bookings/{id:int}/reschedule",async (int id,LocalBookingReschedule input,ClaimsPrincipal user,LocalBookingCommands bookings,CancellationToken ct)=>
            ToHttp(await bookings.RescheduleAsync(Actor(user),id,input,ct))).RequireAuthorization(p=>p.RequireRole("customer"));
        api.MapPost("/customer/bookings/{id:int}/cancel",async (int id,ClaimsPrincipal user,LocalBookingCommands bookings,CancellationToken ct)=>
            ToHttp(await bookings.CancelAsync(Actor(user),id,ct))).RequireAuthorization(p=>p.RequireRole("customer"));
        api.MapGet("/businesses/{id:int}/bookings",async (int id,ClaimsPrincipal user,ILocalBookingOperations bookings,CancellationToken ct)=>
            ToHttp(await bookings.ProviderBookingsAsync(Actor(user),id,ct))).RequireAuthorization(p=>p.RequireRole("provider"));
        api.MapPost("/businesses/{businessId:int}/bookings/{id:int}/status",async (int businessId,int id,LocalBookingStatus input,ClaimsPrincipal user,LocalBookingCommands bookings,CancellationToken ct)=>
            ToHttp(await bookings.ChangeStatusAsync(Actor(user),businessId,id,input,ct))).RequireAuthorization(p=>p.RequireRole("provider"));
    }
}
