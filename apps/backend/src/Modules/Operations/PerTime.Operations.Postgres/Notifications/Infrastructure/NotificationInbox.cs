using Microsoft.EntityFrameworkCore;
using PerTime.Operations;

namespace PerTime.Operations.Postgres;

public sealed class NotificationInbox(OperationsDbContext db,TimeProvider clock) : INotificationInbox
{
    private static readonly string[] CustomerKinds=["appointment_due","recurring_due","capacity_open","relationship_invite","relationship_customer_granted","relationship_customer_rejected","relationship_customer_revoked",..BookingNotification.Kinds("customer")];
    private static readonly string[] ProviderKinds=["relationship_request","relationship_granted","relationship_rejected","relationship_revoked",..BookingNotification.Kinds("provider")];
    public async Task<List<NotificationView>> ReadAsync(Guid account,bool customer,int skip,int take,CancellationToken ct)
    {
        // The customer may have registered after an invitation was sent. Materialize
        // only their own pending invitations using their verified account; provider
        // request never looks up an account or reports whether it exists.
        if(customer)
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO pertime.notifications ("Id","RecipientAccountId","BusinessId","SourceKey","Kind","Message","CreatedUtc")
                SELECT gen_random_uuid(),a."Id",b."Id",'relationship:'||r."Id"::text||':invite','relationship_invite',
                       'درخواست عضویت جدید از '||b."Name",r."CreatedUtc"
                  FROM pertime.accounts a JOIN pertime.customer_relationships r ON r."Mobile"=a."Mobile"
                  JOIN pertime.businesses b ON b."Id"=r."BusinessId"
                 WHERE a."Id"={account} AND r."ConsentState"='pending' AND r."Direction"='provider'
                   AND (r."CustomerAccountId" IS NULL OR r."CustomerAccountId"=a."Id")
                ON CONFLICT ("RecipientAccountId","SourceKey") DO NOTHING
                """,ct);
        return await Own(db,account,customer).AsNoTracking()
            .OrderByDescending(n=>n.CreatedUtc).ThenBy(n=>n.Id).Skip(skip).Take(take)
            .Select(n=>new NotificationView(n.Id,n.Kind,n.Message,n.CreatedUtc,n.ReadUtc)).ToListAsync(ct);
    }

    public async Task<bool> MarkReadAsync(Guid account,bool customer,Guid id,CancellationToken ct)
    {
        var now=clock.GetUtcNow();
        var own=Own(db,account,customer).Where(n=>n.Id==id);
        if(!await own.AnyAsync(ct))return false;
        await own.Where(n=>n.ReadUtc==null).ExecuteUpdateAsync(set=>set.SetProperty(n=>n.ReadUtc,now),ct);
        return true;
    }

    private static IQueryable<Notification> Own(OperationsDbContext db,Guid account,bool isCustomer)=>
        isCustomer?db.Notifications.Where(n=>n.RecipientAccountId==account&&CustomerKinds.Contains(n.Kind)):
        db.Notifications.Where(n=>n.RecipientAccountId==account&&ProviderKinds.Contains(n.Kind)&&
            db.Businesses.Any(b=>b.Id==n.BusinessId&&b.OwnerAccountId==account));

}
