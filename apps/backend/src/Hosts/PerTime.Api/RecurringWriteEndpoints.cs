using System.Security.Claims;
using PerTime.Api;
using PerTime.Operations.Postgres;

public static class RecurringWriteEndpoints
{
    public static void MapRecurringWriteEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/v1/operations/customer/businesses/{businessId:guid}")
            .WithTags("Customer operations").RequireAuthorization(policy => policy.RequireRole("customer"));
        group.MapGet("/preferences", async (Guid businessId, HttpContext context, CancellationToken ct) =>
        {
            if (!TryResolve(context, out var account, out var writes)) return Results.StatusCode(503);
            var prefs = await writes!.PreferencesAsync(account, businessId, ct);
            return prefs is null ? Results.NotFound() : Results.Ok(prefs);
        });
        group.MapPost("/preferences", async (Guid businessId, PreferencesRequest request, HttpContext context, CancellationToken ct) =>
        {
            if (!AccountAuthentication.IsWriteRequest(context)) return Results.StatusCode(403);
            if (!TryResolve(context, out var account, out var writes)) return Results.StatusCode(503);
            if (request.LeadDays is null || request.Enabled is null || request.Weekdays is null) return Results.BadRequest();
            return Result(await writes!.SavePreferencesAsync(account, businessId, request.Weekdays.Value,
                request.Enabled.Value, request.LeadDays.Value, ct,request.SmsEnabled));
        });
        group.MapPost("/reminder-enabled",async(Guid businessId,ReminderEnabledRequest request,HttpContext context,CancellationToken ct)=>{
            if(!AccountAuthentication.IsWriteRequest(context))return Results.StatusCode(403);
            if(!TryResolve(context,out var account,out var writes))return Results.StatusCode(503);
            if(request.Enabled is null)return Results.BadRequest();
            return Result(await writes!.SetReminderEnabledAsync(account,businessId,request.Enabled.Value,ct));
        });
        group.MapPost("/visits/{visitId:guid}/due-date", async (Guid businessId, Guid visitId, OverrideRequest request, HttpContext context, CancellationToken ct) =>
        {
            if (!AccountAuthentication.IsWriteRequest(context)) return Results.StatusCode(403);
            if (!TryResolve(context, out var account, out var writes)) return Results.StatusCode(503);
            if (request.OverrideDate is null && request.Reset != true) return Results.BadRequest();
            return Result(await writes!.SaveOverrideAsync(account, businessId, visitId, request.Reset == true ? null : request.OverrideDate, ct));
        });
    }

    private static bool TryResolve(HttpContext context, out Guid account, out RecurringDueWrites? writes)
    {
        writes = context.RequestServices.GetService<RecurringDueWrites>();
        return Guid.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier), out account) && writes is not null;
    }

    private static IResult Result(DueWriteResult result) => result switch
    {
        DueWriteResult.Saved => Results.NoContent(),
        DueWriteResult.NotFound => Results.NotFound(),
        _ => Results.BadRequest()
    };

    private sealed record PreferencesRequest(int? Weekdays, bool? Enabled, int? LeadDays,bool? SmsEnabled);
    private sealed record ReminderEnabledRequest(bool? Enabled);
    private sealed record OverrideRequest(DateOnly? OverrideDate, bool? Reset);
}
