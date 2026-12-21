using System.Security.Claims;
using PerTime.Api;
using PerTime.Operations.Postgres;

public static class CapacityEndpoints
{
    public static void MapCapacityEndpoints(this WebApplication app)
    {
        var group=app.MapGroup("/api/v1/operations/customer/businesses/{businessId:guid}/capacity-watches").WithTags("Capacity alerts").RequireAuthorization(p=>p.RequireRole("customer"));
        group.MapGet("",async(Guid businessId,HttpContext http,CancellationToken ct)=>{
            if(!Resolve(http,out var actor,out var alerts))return Results.StatusCode(503);
            var view=await alerts!.ListAsync(actor,businessId,ct);return view is null?Results.NotFound():Results.Ok(view);
        });
        group.MapPost("",async(Guid businessId,WatchInput input,HttpContext http,CancellationToken ct)=>{
            if(!AccountAuthentication.IsWriteRequest(http))return Results.StatusCode(403);
            if(!Resolve(http,out var actor,out var alerts))return Results.StatusCode(503);
            return Result(await alerts!.WatchAsync(actor,businessId,input.ServiceId,new(input.Date,input.Start,input.End),ct));
        });
        group.MapPost("/{id:guid}/stop",async(Guid businessId,Guid id,HttpContext http,CancellationToken ct)=>{
            if(!AccountAuthentication.IsWriteRequest(http))return Results.StatusCode(403);
            if(!Resolve(http,out var actor,out var alerts))return Results.StatusCode(503);
            return Result(new(await alerts!.StopAsync(actor,businessId,id,ct)));
        });
    }
    private static bool Resolve(HttpContext http,out Guid actor,out CapacityAlerts? alerts)
    {
        alerts=http.RequestServices.GetService<CapacityAlerts>();
        return Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier),out actor)&&alerts is not null;
    }
    private static IResult Result(BookingResult r)=>r.Outcome switch
    {
        BookingOutcome.Saved=>Results.Ok(new{id=r.BookingId}),BookingOutcome.NotFound=>Results.NotFound(),BookingOutcome.Conflict=>Results.Conflict(),_=>Results.BadRequest()
    };
    private sealed record WatchInput(Guid ServiceId,DateOnly Date,TimeOnly Start,TimeOnly End);
}
