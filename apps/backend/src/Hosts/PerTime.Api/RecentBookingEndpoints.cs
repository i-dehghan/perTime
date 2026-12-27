using System.Security.Claims;
using PerTime.Operations.Bookings.Application;
using PerTime.Operations.Postgres;

namespace PerTime.Api;

internal static class RecentBookingEndpoints
{
    public static void MapRecentBookings(this RouteGroupBuilder customer)
    {
        customer.MapGet("/bookings/recent", async Task<IResult> (int? page, HttpContext http, CancellationToken ct) =>
        {
            if (!Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier), out var account))
                return Results.Unauthorized();
            var number = page ?? 1;
            if (number is < 1 or > RecentCustomerBookings.LastPage) return Results.BadRequest();
            var db = http.RequestServices.GetService<OperationsDbContext>();
            var scope = http.RequestServices.GetService<TenantScope>();
            if (db is null || scope is null) return Results.StatusCode(503);
            var useCase = new RecentCustomerBookings(new RecentBookingReadStore(db, scope, account),
                http.RequestServices.GetRequiredService<TimeProvider>());
            return Results.Ok(await useCase.ReadAsync(number, ct));
        });
    }
}
