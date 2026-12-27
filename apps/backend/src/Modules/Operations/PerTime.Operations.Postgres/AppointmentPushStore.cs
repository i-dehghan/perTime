using Microsoft.EntityFrameworkCore;
using PerTime.Operations;
using System.Security.Cryptography;
using System.Text;

namespace PerTime.Operations.Postgres;

public sealed record PushDestination(string Endpoint,string PublicKey,string AuthSecret);
public sealed record PushReminderClaim(Guid NotificationId,Guid SubscriptionId,Guid AccountId,PushDestination Destination,int Attempts,DateTimeOffset ExpiresUtc);
public sealed record PushReminderCandidate(Guid NotificationId,Guid SubscriptionId);

public sealed class AppointmentPushStore(OperationsDbContext db,BookingEngine locks,TimeProvider clock)
{
    private sealed record SubscriptionRow(Guid Id,Guid AccountId,string Endpoint,string PublicKey,string AuthSecret,bool Active);
    private sealed record DeliveryRow(string State,int Attempts,DateTimeOffset NextAttemptUtc);
    private static string EndpointHash(string endpoint)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(endpoint)));

    public async Task<BookingOutcome> SubscribeAsync(Guid account,PushDestination destination,CancellationToken ct)
    {
        if(!WebPushEncoding.ValidDestination(destination))return BookingOutcome.Invalid;
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        await locks.LockAccount(account,ct);
        if(!await db.AccountRoles.AnyAsync(r=>r.AccountId==account&&r.Role=="customer",ct))return BookingOutcome.NotFound;
        var hash=EndpointHash(destination.Endpoint);
        var existing=await db.Database.SqlQuery<SubscriptionRow>($"""
            SELECT "Id","AccountId","Endpoint","PublicKey","AuthSecret","Active" FROM pertime.customer_push_subscriptions WHERE "EndpointHash"={hash}
            """).SingleOrDefaultAsync(ct);
        if(existing is not null&&existing.AccountId!=account)return BookingOutcome.Conflict;
        if(existing is null&&await db.Database.SqlQuery<int>($"""
            SELECT count(*)::integer AS "Value" FROM pertime.customer_push_subscriptions WHERE "AccountId"={account}
            """).SingleAsync(ct)>=50)return BookingOutcome.Conflict;
        if(existing?.Active!=true&&await db.Database.SqlQuery<int>($"""
            SELECT count(*)::integer AS "Value" FROM pertime.customer_push_subscriptions WHERE "AccountId"={account} AND "Active"
            """).SingleAsync(ct)>=10)return BookingOutcome.Conflict;
        var count=await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO pertime.customer_push_subscriptions AS s ("Id","AccountId","EndpointHash","Endpoint","PublicKey","AuthSecret","Active","UpdatedUtc")
            VALUES ({Guid.NewGuid()},{account},{hash},{destination.Endpoint},{destination.PublicKey},{destination.AuthSecret},true,{clock.GetUtcNow()})
            ON CONFLICT ("EndpointHash") DO UPDATE SET "Endpoint"=EXCLUDED."Endpoint","PublicKey"=EXCLUDED."PublicKey",
                "AuthSecret"=EXCLUDED."AuthSecret","Active"=true,"UpdatedUtc"=EXCLUDED."UpdatedUtc"
            WHERE s."AccountId"=EXCLUDED."AccountId"
            """,ct);
        await tx.CommitAsync(ct);return count==1?BookingOutcome.Saved:BookingOutcome.Conflict;
    }
    public async Task RevokeAsync(Guid account,string endpoint,CancellationToken ct)
    {
        if(endpoint is null||endpoint.Length>2048)return;
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        await locks.LockAccount(account,ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE pertime.customer_push_subscriptions SET "Active"=false,"UpdatedUtc"={clock.GetUtcNow()}
            WHERE "AccountId"={account} AND "EndpointHash"={EndpointHash(endpoint)}
            """,ct);
        await tx.CommitAsync(ct);
    }

    public Task<List<PushReminderCandidate>> CandidatesAsync(DateTimeOffset cutover,Guid afterNotice,Guid afterSubscription,CancellationToken ct)=>
        db.Database.SqlQuery<PushReminderCandidate>($"""
           SELECT n."Id" AS "NotificationId",s."Id" AS "SubscriptionId"
             FROM pertime.notifications n JOIN pertime.customer_push_subscriptions s ON s."AccountId"=n."RecipientAccountId" AND s."Active"
             LEFT JOIN pertime.appointment_push_deliveries d ON d."NotificationId"=n."Id" AND d."SubscriptionId"=s."Id"
            WHERE n."Kind"='appointment_due' AND n."CreatedUtc">={cutover} AND n."CreatedUtc">={clock.GetUtcNow().AddDays(-31)} AND n."BusinessId" IS NOT NULL
              AND (n."Id",s."Id")>({afterNotice},{afterSubscription})
              AND (d."NotificationId" IS NULL OR (d."State"='retry' AND d."Attempts"<4 AND d."NextAttemptUtc"<={clock.GetUtcNow()}))
            ORDER BY n."Id",s."Id" LIMIT 100
           """).ToListAsync(ct);

    public async Task<PushReminderClaim?> ClaimAsync(PushReminderCandidate candidate,DateTimeOffset cutover,CancellationToken ct)
    {
        var notice=await db.Notifications.AsNoTracking().SingleOrDefaultAsync(n=>n.Id==candidate.NotificationId&&n.Kind=="appointment_due"&&n.CreatedUtc>=cutover,ct);
        if(notice?.BusinessId is not {} business)return null;
        var account=notice.RecipientAccountId;
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        await locks.LockAccount(account,ct);
        if(await locks.LockBusiness(business,ct) is null||await locks.LockRelationship(account,business,ct) is not {} relation)return null;
        var now=clock.GetUtcNow();
        if(!await AppointmentReminderStore.IsCurrentAsync(db,notice,relation.Id,now,false,ct))return null;
        var subscription=await db.Database.SqlQuery<SubscriptionRow>($"""
            SELECT "Id","AccountId","Endpoint","PublicKey","AuthSecret","Active" FROM pertime.customer_push_subscriptions
            WHERE "Id"={candidate.SubscriptionId} AND "AccountId"={account} AND "Active"
            """).SingleOrDefaultAsync(ct);
        if(subscription is null)return null;
        var destination=new PushDestination(subscription.Endpoint,subscription.PublicKey,subscription.AuthSecret);
        if(!WebPushEncoding.ValidDestination(destination)||!AppointmentReminderPolicy.TrySource(notice.SourceKey,out _,out var date,out var start)||
            AppointmentReminderPolicy.AppointmentUtc(date,start) is not {} expiry||expiry<=now)return null;
        var old=await db.Database.SqlQuery<DeliveryRow>($"""
            SELECT "State","Attempts","NextAttemptUtc" FROM pertime.appointment_push_deliveries
            WHERE "NotificationId"={notice.Id} AND "SubscriptionId"={subscription.Id}
            """).SingleOrDefaultAsync(ct);
        var attempts=old is null?1:old.Attempts+1;
        if(old is not null&&(old.State!="retry"||old.NextAttemptUtc>now||attempts>4))return null;
        var count=await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO pertime.appointment_push_deliveries AS d ("NotificationId","SubscriptionId","State","Attempts","NextAttemptUtc")
            VALUES ({notice.Id},{subscription.Id},'sending',{attempts},{now})
            ON CONFLICT ("NotificationId","SubscriptionId") DO UPDATE SET "State"='sending',"Attempts"=EXCLUDED."Attempts","NextAttemptUtc"=EXCLUDED."NextAttemptUtc"
            WHERE d."State"='retry' AND d."Attempts"<4 AND d."NextAttemptUtc"<={now}
            """,ct);
        if(count!=1)return null;
        await tx.CommitAsync(ct);return new(notice.Id,subscription.Id,account,destination,attempts,expiry);
    }
    public async Task CompleteAsync(PushReminderClaim claim,string outcome,CancellationToken ct)
    {
        if(outcome is not ("accepted" or "gone" or "retry" or "failed" or "unknown"))throw new ArgumentException("Invalid outcome.",nameof(outcome));
        var state=outcome=="gone"||outcome=="retry"&&claim.Attempts>=4?"failed":outcome;
        var next=clock.GetUtcNow().AddMinutes(Math.Pow(2,claim.Attempts));
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        await locks.LockAccount(claim.AccountId,ct);
        var changed=await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE pertime.appointment_push_deliveries SET "State"={state},"NextAttemptUtc"={next}
            WHERE "NotificationId"={claim.NotificationId} AND "SubscriptionId"={claim.SubscriptionId} AND "State"='sending' AND "Attempts"={claim.Attempts}
            """,ct);
        if(changed==1&&outcome=="gone")await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE pertime.customer_push_subscriptions SET "Active"=false,"UpdatedUtc"={clock.GetUtcNow()}
            WHERE "Id"={claim.SubscriptionId} AND "AccountId"={claim.AccountId} AND "PublicKey"={claim.Destination.PublicKey}
                AND "AuthSecret"={claim.Destination.AuthSecret}
            """,ct);
        await tx.CommitAsync(ct);
    }
}
