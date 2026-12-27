using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using PerTime.Api;
using PerTime.Operations;
using PerTime.Operations.Postgres;

public static class NotificationEndpoints
{
    private static readonly string[] CustomerKinds=["appointment_due","recurring_due","capacity_open","relationship_invite","relationship_customer_granted","relationship_customer_rejected","relationship_customer_revoked",..BookingNotification.Kinds("customer")];
    private static readonly string[] ProviderKinds=["relationship_granted","relationship_rejected","relationship_revoked",..BookingNotification.Kinds("provider")];
    public static void MapNotificationEndpoints(this WebApplication app)
    {
        foreach(var role in new[]{"customer","provider"})
        {
            var isCustomer=role=="customer";
            var group = app.MapGroup($"/api/v1/operations/{role}/notifications")
                .WithTags("Notifications").RequireAuthorization(policy => policy.RequireRole(role));
            group.MapGet("", async (HttpContext http, int? page, int? size, CancellationToken ct) =>
            {
                if (!TryResolve(http, out var account, out var db)) return Results.StatusCode(503);
                var number = page ?? 1; var limit = size ?? 50;
                if (number is < 1 or > 10000 || limit is < 1 or > 100) return Results.BadRequest();
                // The customer may have registered after an invitation was sent. Materialize
                // only their own pending invitations using their verified account; provider
                // request never looks up an account or reports whether it exists.
                if(isCustomer)
                    await db!.Database.ExecuteSqlInterpolatedAsync($"""
                        INSERT INTO pertime.notifications ("Id","RecipientAccountId","BusinessId","SourceKey","Kind","Message","CreatedUtc")
                        SELECT gen_random_uuid(),a."Id",b."Id",'relationship:'||r."Id"::text||':invite','relationship_invite',
                               'درخواست عضویت جدید از '||b."Name",r."CreatedUtc"
                          FROM pertime.accounts a JOIN pertime.customer_relationships r ON r."Mobile"=a."Mobile"
                          JOIN pertime.businesses b ON b."Id"=r."BusinessId"
                         WHERE a."Id"={account} AND r."ConsentState"='pending'
                           AND (r."CustomerAccountId" IS NULL OR r."CustomerAccountId"=a."Id")
                        ON CONFLICT ("RecipientAccountId","SourceKey") DO NOTHING
                        """,ct);
                return Results.Ok(await Own(db!,account,isCustomer).AsNoTracking()
                    .OrderByDescending(n => n.CreatedUtc).ThenBy(n => n.Id).Skip((number - 1) * limit).Take(limit)
                    .Select(n => new NotificationView(n.Id, n.Kind, n.Message, n.CreatedUtc, n.ReadUtc)).ToListAsync(ct));
            });
            group.MapPost("/{id:guid}/read", async (Guid id, HttpContext http, CancellationToken ct) =>
            {
                if (!AccountAuthentication.IsWriteRequest(http)) return Results.StatusCode(403);
                if (!TryResolve(http, out var account, out var db)) return Results.StatusCode(503);
                var now = http.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow();
                var own = Own(db!,account,isCustomer).Where(n=>n.Id==id);
                if (!await own.AnyAsync(ct)) return Results.NotFound();
                await own.Where(n => n.ReadUtc == null).ExecuteUpdateAsync(set => set.SetProperty(n => n.ReadUtc, now), ct);
                return Results.NoContent();
            });
        }
    }

    private static IQueryable<Notification> Own(OperationsDbContext db,Guid account,bool isCustomer)=>
        isCustomer?db.Notifications.Where(n=>n.RecipientAccountId==account&&CustomerKinds.Contains(n.Kind)):
        db.Notifications.Where(n=>n.RecipientAccountId==account&&ProviderKinds.Contains(n.Kind)&&
            db.Businesses.Any(b=>b.Id==n.BusinessId&&b.OwnerAccountId==account));

    private static bool TryResolve(HttpContext http, out Guid account, out OperationsDbContext? db)
    {
        db = http.RequestServices.GetService<OperationsDbContext>();
        return Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier), out account) && db is not null;
    }

    private sealed record NotificationView(Guid Id, string Kind, string Message, DateTimeOffset CreatedUtc, DateTimeOffset? ReadUtc);
}
