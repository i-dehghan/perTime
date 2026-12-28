using PerTime.Operations;
using System.Security.Claims;
using PerTime.Api;

public static class OperationsReadEndpoints
{
    public static void MapOperationsReadEndpoints(this WebApplication app)
    {
        var provider = app.MapGroup("/api/v1/operations/provider").WithTags("Provider operations")
            .RequireAuthorization(policy => policy.RequireRole("provider"));
        var customer = app.MapGroup("/api/v1/operations/customer").WithTags("Customer operations")
            .RequireAuthorization(policy => policy.RequireRole("customer"));

        customer.MapExplore();
        customer.MapRecentBookings();

        provider.MapGet("/businesses", (HttpContext http, int? page, int? size, CancellationToken ct) =>
            Scoped(http, page, size, (queries, account, skip, take) => queries.ProviderBusinessesAsync(account,skip,take,ct)));
        customer.MapGet("/businesses", (HttpContext http, int? page, int? size, CancellationToken ct) =>
            Scoped(http, page, size, (queries, account, skip, take) => queries.CustomerBusinessesAsync(account,skip,take,ct)));

        customer.MapPost("/businesses/{businessId:guid}/saved",async (Guid businessId, SavedInput input,HttpContext http,CancellationToken ct)=>{
            if(!AccountAuthentication.IsWriteRequest(http))return Results.StatusCode(403);
            if(input.Saved is null)return Results.BadRequest();
            if(!Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier),out var account)||
                http.RequestServices.GetService<ISavedBusinessPreferences>() is not { } saved)return Results.StatusCode(503);
            return await saved.SetAsync(account,businessId,input.Saved.Value,ct)?Results.NoContent():Results.NotFound();
        });

        provider.MapGet("/businesses/{businessId:guid}/customers", (Guid businessId, HttpContext http, int? page, int? size, CancellationToken ct) =>
            BusinessScoped(http, businessId, false, page, size, ct, (queries, account, skip, take) => queries.ProviderCustomersAsync(account,businessId,skip,take,ct)));

        provider.MapGet("/businesses/{businessId:guid}/visits", (Guid businessId, HttpContext http, int? page, int? size, CancellationToken ct) =>
            BusinessScoped(http, businessId, false, page, size, ct, (queries, account, skip, take) => queries.ProviderVisitsAsync(account,businessId,skip,take,ct)));

        customer.MapGet("/businesses/{businessId:guid}/visits", (Guid businessId, HttpContext http, int? page, int? size, CancellationToken ct) =>
            BusinessScoped(http, businessId, true, page, size, ct, (queries, account, skip, take) => queries.CustomerVisitsAsync(account,businessId,skip,take,ct)));

        customer.MapGet("/recurring", (HttpContext http, int? page, int? size, CancellationToken ct) =>
            Scoped(http, page, size, async (_, account, skip, take) =>
                (await http.RequestServices.GetRequiredService<IRecurringDueQueries>().ForCustomer(account, skip, take, ct))
                    .Select(CustomerRecurringView.From).ToList()));

        provider.MapGet("/businesses/{businessId:guid}/recurring", (Guid businessId, HttpContext http, int? page, int? size, CancellationToken ct) =>
            BusinessScoped(http, businessId, false, page, size, ct, async (_, account, skip, take) =>
                await http.RequestServices.GetRequiredService<IRecurringDueQueries>().ForProvider(account, businessId, skip, take, ct)));

        customer.MapGet("/businesses/{businessId:guid}/recurring", (Guid businessId, HttpContext http, int? page, int? size, CancellationToken ct) =>
            BusinessScoped(http, businessId, true, page, size, ct, async (_, account, skip, take) =>
                (await http.RequestServices.GetRequiredService<IRecurringDueQueries>().ForCustomer(account, businessId, skip, take, ct))
                    .Select(CustomerRecurringView.From).ToList()));

        provider.MapGet("/businesses/{businessId:guid}/bookings", (Guid businessId, HttpContext http, int? page, int? size, CancellationToken ct) =>
            BusinessScoped(http, businessId, false, page, size, ct, (queries, account, skip, take) => queries.ProviderBookingsAsync(account,businessId,skip,take,ct)));

        customer.MapGet("/businesses/{businessId:guid}/bookings", (Guid businessId, HttpContext http, int? page, int? size, CancellationToken ct) =>
            BusinessScoped(http, businessId, true, page, size, ct, (queries, account, skip, take) => queries.CustomerBookingsAsync(account,businessId,skip,take,ct)));
    }

    private static async Task<IResult> Scoped<T>(HttpContext http, int? page, int? size,
        Func<IOperationsReadQueries, Guid, int, int, Task<List<T>>> read)
    {
        if (!Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier), out var account)) return Results.Unauthorized();
        var scope = http.RequestServices.GetService<IOperationsReadQueries>();
        if (scope is null) return Results.StatusCode(503);
        var number = page ?? 1; var limit = size ?? 50;
        if (number is < 1 or > 10000 || limit is < 1 or > 100) return Results.BadRequest();
        return Results.Ok(await read(scope, account, (number - 1) * limit, limit));
    }

    private static async Task<IResult> BusinessScoped<T>(HttpContext http, Guid businessId, bool customer, int? page, int? size,
        CancellationToken ct, Func<IOperationsReadQueries, Guid, int, int, Task<List<T>>> read)
    {
        if (!Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier), out var account)) return Results.Unauthorized();
        var scope = http.RequestServices.GetService<IOperationsReadQueries>();
        if (scope is null) return Results.StatusCode(503);
        if (!await scope.IsVisibleAsync(account,businessId,customer,ct)) return Results.NotFound();
        return await Scoped(http, page, size, read);
    }

    private sealed record SavedInput(bool? Saved);
}
