using System.Security.Claims;
using PerTime.Api;
using PerTime.Operations.Postgres;

public static class BookingEndpoints
{
    public static void MapBookingEndpoints(this WebApplication app)
    {
        var customer=app.MapGroup("/api/v1/operations/customer/businesses/{businessId:guid}")
            .WithTags("Customer booking").RequireAuthorization(p=>p.RequireRole("customer"));
        var provider=app.MapGroup("/api/v1/operations/provider/businesses/{businessId:guid}")
            .WithTags("Provider booking").RequireAuthorization(p=>p.RequireRole("provider"));
        customer.MapGet("/booking-options",async (Guid businessId,HttpContext context,CancellationToken ct)=>{
            if(!Resolve(context,out var actor,out var engine))return Results.StatusCode(503);
            var options=await engine!.OptionsAsync(actor,businessId,ct);return options is null?Results.NotFound():Results.Ok(options);
        });
        customer.MapGet("/booking-availability",async (Guid businessId,DateOnly date,Guid? exclude,bool? slots,Guid? serviceId,HttpContext context,CancellationToken ct)=>{
            if(!Resolve(context,out var actor,out var engine))return Results.StatusCode(503);
            var ranges=await engine!.AvailabilityAsync(actor,businessId,date,exclude,ct,slots==true,serviceId);
            return ranges is null?Results.NotFound():Results.Ok(ranges);
        });
        customer.MapPost("/bookings",async (Guid businessId,NewBooking input,HttpContext context,CancellationToken ct)=>{
            if(!AccountAuthentication.IsWriteRequest(context))return Results.StatusCode(403);
            if(!Resolve(context,out var actor,out var engine))return Results.StatusCode(503);
            return Committed(context,await engine!.CreateAsync(actor,businessId,input.ServiceId,new(input.Date,input.Start,input.End),ct));
        });
        customer.MapPost("/bookings/{id:guid}/reschedule",async (Guid businessId,Guid id,BookingSlot input,HttpContext context,CancellationToken ct)=>{
            if(!AccountAuthentication.IsWriteRequest(context))return Results.StatusCode(403);
            if(!Resolve(context,out var actor,out var engine))return Results.StatusCode(503);
            return Committed(context,await engine!.ChangeAsync(actor,false,businessId,id,"rescheduled",input,ct));
        });
        customer.MapPost("/bookings/{id:guid}/cancel",async (Guid businessId,Guid id,HttpContext context,CancellationToken ct)=>{
            if(!AccountAuthentication.IsWriteRequest(context))return Results.StatusCode(403);
            if(!Resolve(context,out var actor,out var engine))return Results.StatusCode(503);
            return Committed(context,await engine!.ChangeAsync(actor,false,businessId,id,"cancelled",null,ct));
        });
        provider.MapPost("/bookings/{id:guid}/status",async (Guid businessId,Guid id,StatusInput input,HttpContext context,CancellationToken ct)=>{
            if(!AccountAuthentication.IsWriteRequest(context))return Results.StatusCode(403);
            if(!Resolve(context,out var actor,out var engine))return Results.StatusCode(503);
            return Committed(context,await engine!.ChangeAsync(actor,true,businessId,id,input.Status??"",null,ct));
        });
        provider.MapGet("/work-schedule",async (Guid businessId,HttpContext context,CancellationToken ct)=>{
            if(!Guid.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier),out var owner)||context.RequestServices.GetService<BusinessSchedule>() is not { } schedule)return Results.StatusCode(503);
            var value=await schedule.ReadAsync(owner,businessId,ct);return value is null?Results.NotFound():Results.Ok(value);
        });
        provider.MapPost("/work-schedule",async (Guid businessId,WorkSchedule input,HttpContext context,CancellationToken ct)=>{
            if(!AccountAuthentication.IsWriteRequest(context))return Results.StatusCode(403);
            if(!Guid.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier),out var owner)||context.RequestServices.GetService<BusinessSchedule>() is not { } schedule)return Results.StatusCode(503);
            return Result(new(await schedule.SaveAsync(owner,businessId,input,ct)));
        });
        provider.MapPost("/booking-capacity",async (Guid businessId,CapacityInput input,HttpContext context,CancellationToken ct)=>{
            if(!AccountAuthentication.IsWriteRequest(context))return Results.StatusCode(403);
            if(!Resolve(context,out var actor,out var engine))return Results.StatusCode(503);
            return Result(new(await engine!.SetCapacityAsync(actor,businessId,input.Capacity,ct)));
        });
    }

    private static bool Resolve(HttpContext http,out Guid actor,out BookingEngine? engine)
    {
        engine=http.RequestServices.GetService<BookingEngine>();
        return Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier),out actor)&&engine is not null;
    }
    private static IResult Committed(HttpContext context, BookingResult result)
    {
        if(result.Change is { } change)
            context.RequestServices.GetRequiredService<BookingRealtimeBus>().Publish(change.Customer.ToString(),change.Provider.ToString());
        return Result(result);
    }
    private static IResult Result(BookingResult result)=>result.Outcome switch
    {
        BookingOutcome.Saved=>result.BookingId is Guid id?Results.Ok(new{id}):Results.NoContent(),
        BookingOutcome.NotFound=>Results.NotFound(),
        BookingOutcome.Conflict=>Results.Conflict(),
        _=>Results.BadRequest()
    };
    private sealed record NewBooking(Guid ServiceId,DateOnly Date,TimeOnly Start,TimeOnly End);
    private sealed record StatusInput(string? Status);
    private sealed record CapacityInput(int Capacity);
}
