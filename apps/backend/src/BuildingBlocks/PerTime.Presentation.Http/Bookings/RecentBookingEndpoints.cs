using System.Security.Claims;
using PerTime.Operations.Bookings.Application;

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
            var query = http.RequestServices.GetService<RecentCustomerBookingQuery>();
            if (query is null) return Results.StatusCode(503);
            return Results.Ok(await query.ReadAsync(account,number,ct));
        });
    }
}
