using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using PerTime.Api;
using PerTime.Operations.Postgres;

public static class NotificationEndpoints
{
    public static void MapNotificationEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/v1/operations/customer/notifications")
            .WithTags("Customer notifications").RequireAuthorization(policy => policy.RequireRole("customer"));
        group.MapGet("", async (HttpContext http, int? page, int? size, CancellationToken ct) =>
        {
            if (!TryResolve(http, out var account, out var db)) return Results.StatusCode(503);
            var number = page ?? 1; var limit = size ?? 50;
            if (number is < 1 or > 10000 || limit is < 1 or > 100) return Results.BadRequest();
            return Results.Ok(await db!.Notifications.AsNoTracking()
                .Where(n => n.RecipientAccountId == account && (n.Kind == "recurring_due" || n.Kind == "capacity_open"))
                .OrderByDescending(n => n.CreatedUtc).ThenBy(n => n.Id).Skip((number - 1) * limit).Take(limit)
                .Select(n => new NotificationView(n.Id, n.Kind, n.Message, n.CreatedUtc, n.ReadUtc)).ToListAsync(ct));
        });
        group.MapPost("/{id:guid}/read", async (Guid id, HttpContext http, CancellationToken ct) =>
        {
            if (!AccountAuthentication.IsWriteRequest(http)) return Results.StatusCode(403);
            if (!TryResolve(http, out var account, out var db)) return Results.StatusCode(503);
            var now = http.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow();
            var own = db!.Notifications.Where(n => n.Id == id && n.RecipientAccountId == account && (n.Kind == "recurring_due" || n.Kind == "capacity_open"));
            if (!await own.AnyAsync(ct)) return Results.NotFound();
            await own.Where(n => n.ReadUtc == null).ExecuteUpdateAsync(set => set.SetProperty(n => n.ReadUtc, now), ct);
            return Results.NoContent();
        });
    }

    private static bool TryResolve(HttpContext http, out Guid account, out OperationsDbContext? db)
    {
        db = http.RequestServices.GetService<OperationsDbContext>();
        return Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier), out account) && db is not null;
    }

    private sealed record NotificationView(Guid Id, string Kind, string Message, DateTimeOffset CreatedUtc, DateTimeOffset? ReadUtc);
}
