using Microsoft.EntityFrameworkCore;
using PerTime.Operations;

namespace PerTime.Operations.Postgres;

/// <summary>Appointment-specific scheduling and a durable in-app notice. All writes
/// share account/business/relationship locks with booking mutations and SMS claims.</summary>
public sealed class AppointmentReminderStore(OperationsDbContext db,BookingEngine locks,TenantScope tenant,TimeProvider clock) : IAppointmentReminderStore
{
    private sealed record Candidate(Guid BookingId,Guid AccountId,Guid BusinessId);
    private sealed record PreferenceRow(bool Enabled,int Amount,string Unit,bool SmsEnabled,bool PushEnabled)
    {
        public AppointmentReminderPreference Value()=>new(Enabled,Amount,Unit,SmsEnabled,PushEnabled);
    }
    private static async Task<AppointmentReminderPreference> Preference(OperationsDbContext db,Guid booking,CancellationToken ct)=>
        (await db.Database.SqlQuery<PreferenceRow>($"""
            SELECT "Enabled","Amount","Unit","SmsEnabled","PushEnabled" FROM pertime.appointment_reminders WHERE "BookingId"={booking}
            """).SingleOrDefaultAsync(ct))?.Value()??AppointmentReminderPreference.Disabled;

    public async Task<AppointmentReminderPreference?> ReadAsync(Guid account,Guid business,Guid booking,CancellationToken ct)
    {
        if(!await tenant.CustomerBookings(account,business).AnyAsync(b=>b.Id==booking,ct)) return null;
        return await Preference(db,booking,ct);
    }
    public async Task<BookingOutcome> SaveAsync(Guid account,Guid business,Guid booking,AppointmentReminderPreference value,CancellationToken ct)
    {
        if(value is null||!value.IsValid)return BookingOutcome.Invalid;
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        await locks.LockAccount(account,ct);
        if(await locks.LockBusiness(business,ct) is null||await locks.LockRelationship(account,business,ct) is not {} relation)return BookingOutcome.NotFound;
        var row=await db.Bookings.AsNoTracking().SingleOrDefaultAsync(b=>b.Id==booking&&b.BusinessId==business&&b.CustomerRelationshipId==relation.Id,ct);
        if(row is null)return BookingOutcome.NotFound;
        if(row.Status is not ("pending" or "accepted")||AppointmentReminderPolicy.AppointmentUtc(row.Date,row.Start) is not {} appointment||appointment<=clock.GetUtcNow())return BookingOutcome.Conflict;
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO pertime.appointment_reminders ("BookingId","Enabled","Amount","Unit","SmsEnabled","PushEnabled")
            VALUES ({booking},{value.Enabled},{value.Amount},{value.Unit},{value.SmsEnabled},{value.PushEnabled})
            ON CONFLICT ("BookingId") DO UPDATE SET "Enabled"=EXCLUDED."Enabled","Amount"=EXCLUDED."Amount","Unit"=EXCLUDED."Unit",
                "SmsEnabled"=EXCLUDED."SmsEnabled","PushEnabled"=EXCLUDED."PushEnabled"
            """,ct);
        await tx.CommitAsync(ct);return BookingOutcome.Saved;
    }

    public async Task<int> GenerateAsync(CancellationToken ct)
    {
        var today=DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(),TimeZoneInfo.FindSystemTimeZoneById("Asia/Tehran")).DateTime);
        var until=today.AddDays(31);
        var after=Guid.Empty;var created=0;
        for(;;)
        {
            var candidates=await db.Database.SqlQuery<Candidate>($"""
                SELECT b."Id" AS "BookingId",r."CustomerAccountId" AS "AccountId",b."BusinessId"
                  FROM pertime.appointment_reminders p JOIN pertime.bookings b ON b."Id"=p."BookingId"
                  JOIN pertime.customer_relationships r ON r."Id"=b."CustomerRelationshipId"
                 WHERE p."Enabled" AND b."Status"='accepted' AND b."Date">={today} AND b."Date"<={until}
                   AND r."ConsentState"='granted' AND r."ConsentedUtc" IS NOT NULL AND r."CustomerAccountId" IS NOT NULL AND b."Id">{after}
                 ORDER BY b."Id" LIMIT 100
                """).ToListAsync(ct);
            if(candidates.Count==0)return created;
            foreach(var candidate in candidates)
                created+=await GenerateOneAsync(candidate,ct);
            if(candidates.Count<100)return created;
            after=candidates[^1].BookingId;
        }
    }

    private async Task<int> GenerateOneAsync(Candidate candidate,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        await locks.LockAccount(candidate.AccountId,ct);
        if(await locks.LockBusiness(candidate.BusinessId,ct) is null||await locks.LockRelationship(candidate.AccountId,candidate.BusinessId,ct) is not {} relation)return 0;
        var row=await tenant.CustomerBookings(candidate.AccountId,candidate.BusinessId).SingleOrDefaultAsync(b=>b.Id==candidate.BookingId&&b.Status=="accepted",ct);
        if(row is null||row.CustomerRelationshipId!=relation.Id||await tenant.MutedBusinesses(candidate.AccountId).ContainsAsync(candidate.BusinessId,ct))return 0;
        var now=clock.GetUtcNow();
        var preference=await Preference(db,row.Id,ct);
        if(!AppointmentReminderPolicy.IsDue(row.Date,row.Start,preference,now))return 0;
        var source=AppointmentReminderPolicy.SourceKey(row.Id,row.Date,row.Start);
        var count=await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO pertime.notifications ("Id","RecipientAccountId","BusinessId","SourceKey","Kind","Message","CreatedUtc","ReadUtc")
            VALUES ({Guid.NewGuid()},{candidate.AccountId},{candidate.BusinessId},{source},'appointment_due',{AppointmentReminderPolicy.Message(row.Date,row.Start)},{now},NULL)
            ON CONFLICT ("RecipientAccountId","SourceKey") DO NOTHING
            """,ct);
        await tx.CommitAsync(ct);return count;
    }

    // Must run under the same ordered locks used by mutations before external
    // delivery is claimed. Old notices remain in history but never trigger a stale send.
    internal static async Task<bool> IsCurrentAsync(OperationsDbContext db,Notification notification,Guid relationshipId,DateTimeOffset now,bool sms,CancellationToken ct)
    {
        if(notification.Kind!="appointment_due"||notification.BusinessId is not {} business||
            !AppointmentReminderPolicy.TrySource(notification.SourceKey,out var booking,out var date,out var start))return false;
        if(!await db.Bookings.AsNoTracking().AnyAsync(b=>b.Id==booking&&b.BusinessId==business&&b.CustomerRelationshipId==relationshipId&&b.Status=="accepted"&&b.Date==date&&b.Start==start,ct))return false;
        if(await db.ReminderPreferences.AsNoTracking().AnyAsync(p=>p.CustomerRelationshipId==relationshipId&&!p.Enabled,ct))return false;
        var pref=await Preference(db,booking,ct);
        return (sms?pref.SmsEnabled:pref.PushEnabled)&&AppointmentReminderPolicy.IsDue(date,start,pref,now);
    }
}
