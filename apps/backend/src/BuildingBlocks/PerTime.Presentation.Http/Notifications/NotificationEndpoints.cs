using System.Security.Claims;
using PerTime.Api;
using PerTime.Operations;

public static class NotificationEndpoints
{
    public static void MapNotificationEndpoints(this WebApplication app)
    {
        foreach(var role in new[]{"customer","provider"})
        {
            var isCustomer=role=="customer";
            var group = app.MapGroup($"/api/v1/operations/{role}/notifications")
                .WithTags("Notifications").RequireAuthorization(policy => policy.RequireRole(role));
            group.MapGet("", async (HttpContext http, int? page, int? size, CancellationToken ct) =>
            {
                if (!TryResolve(http, out var account, out var inbox)) return Results.StatusCode(503);
                var number = page ?? 1; var limit = size ?? 50;
                var view=await inbox!.ReadAsync(account,isCustomer,number,limit,ct);
                return view is null?Results.BadRequest():Results.Ok(view);
            });
            group.MapPost("/{id:guid}/read", async (Guid id, HttpContext http, CancellationToken ct) =>
            {
                if (!AccountAuthentication.IsWriteRequest(http)) return Results.StatusCode(403);
                if (!TryResolve(http, out var account, out var inbox)) return Results.StatusCode(503);
                return await inbox!.MarkReadAsync(account,isCustomer,id,ct)?Results.NoContent():Results.NotFound();
            });
        }
    }

    private static bool TryResolve(HttpContext http, out Guid account, out NotificationInboxUseCases? inbox)
    {
        inbox = http.RequestServices.GetService<NotificationInboxUseCases>();
        return Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier), out account) && inbox is not null;
    }
}
