using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PerTime.Operations;

namespace PerTime.Operations.Postgres;

public sealed record CapacityWatchView(Guid Id,Guid BusinessServiceId,string ServiceName,DateOnly Date,TimeOnly Start,TimeOnly End,bool IsActive,DateTimeOffset? FulfilledUtc);
public sealed class CapacityAlerts(OperationsDbContext db,TenantScope tenant,BookingEngine engine,TimeProvider clock)
{
    public async Task<BookingResult> WatchAsync(Guid customer,Guid businessId,Guid service,BookingSlot slot,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        await engine.LockAccount(customer,ct);
        var business=await engine.LockBusiness(businessId,ct);var relation=await engine.LockRelationship(customer,businessId,ct);
        var offer=await db.BusinessServices.AsNoTracking().SingleOrDefaultAsync(s=>s.Id==service&&s.BusinessId==businessId&&s.IsActive,ct);
        if(business is null||relation is null||offer is null)return new(BookingOutcome.NotFound);
        if(await db.ReminderPreferences.AsNoTracking().AnyAsync(p=>p.CustomerRelationshipId==relation.Id&&!p.Enabled,ct))return new(BookingOutcome.Conflict);
        if(!await engine.ValidScheduleSlot(business,slot,ct,true,offer.DurationMinutes))return new(BookingOutcome.Conflict);
        var active=await db.CapacityWatches.AsNoTracking().SingleOrDefaultAsync(w=>w.IsActive&&w.CustomerAccountId==customer&&w.BusinessId==businessId&&
            w.BusinessServiceId==service&&w.Date==slot.Date&&w.Start==slot.Start&&w.End==slot.End,ct);
        if(active!=null)return new(BookingOutcome.Saved,active.Id);
        var row=new CapacityWatch{Id=Guid.NewGuid(),CustomerAccountId=customer,BusinessId=businessId,CustomerRelationshipId=relation.Id,BusinessServiceId=service,
            Date=slot.Date,Start=slot.Start,End=slot.End,CreatedUtc=clock.GetUtcNow()};
        db.CapacityWatches.Add(row);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new(BookingOutcome.Saved,row.Id);
    }

    public async Task<List<CapacityWatchView>?> ListAsync(Guid customer,Guid business,CancellationToken ct)
    {
        if(!await tenant.CustomerBusinesses(customer).AnyAsync(b=>b.Id==business,ct))return null;
        return await (from w in db.CapacityWatches.AsNoTracking().Where(w=>w.CustomerAccountId==customer&&w.BusinessId==business)
            join s in tenant.CustomerServices(customer,business) on w.BusinessServiceId equals s.Id
            orderby w.CreatedUtc descending,w.Id
            select new CapacityWatchView(w.Id,w.BusinessServiceId,s.Name,w.Date,w.Start,w.End,w.IsActive,w.FulfilledUtc)).ToListAsync(ct);
    }

    public async Task<BookingOutcome> StopAsync(Guid customer,Guid business,Guid id,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        await engine.LockAccount(customer,ct);
        if(await engine.LockBusiness(business,ct) is null||await engine.LockRelationship(customer,business,ct) is null)return BookingOutcome.NotFound;
        var row=await db.CapacityWatches.SingleOrDefaultAsync(w=>w.Id==id&&w.CustomerAccountId==customer&&w.BusinessId==business,ct);
        if(row is null)return BookingOutcome.NotFound;
        row.IsActive=false;await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return BookingOutcome.Saved;
    }

    public async Task<int> GenerateAsync(CancellationToken ct)
    {
        var count=0;var cursor=Guid.Empty;
        // Keyset paging avoids skipping watches when this pass fulfils earlier rows.
        for(;;)
        {
            var batch=await db.CapacityWatches.AsNoTracking().Where(w=>w.IsActive&&w.Id.CompareTo(cursor)>0)
                .OrderBy(w=>w.Id).Take(100).ToListAsync(ct);
            if(batch.Count==0)return count;
            foreach(var candidate in batch){ct.ThrowIfCancellationRequested();count+=await FulfillAsync(candidate,ct);}
            cursor=batch[^1].Id;
        }
    }

    private async Task<int> FulfillAsync(CapacityWatch candidate,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        await engine.LockAccount(candidate.CustomerAccountId,ct);
        var business=await engine.LockBusiness(candidate.BusinessId,ct);var relation=await engine.LockRelationship(candidate.CustomerAccountId,candidate.BusinessId,ct);
        var watch=await db.CapacityWatches.SingleOrDefaultAsync(w=>w.Id==candidate.Id&&w.IsActive,ct);
        if(watch is null)return 0;
        var now=TimeZoneInfo.ConvertTime(clock.GetUtcNow(),TimeZoneInfo.FindSystemTimeZoneById("Asia/Tehran"));
        var today=DateOnly.FromDateTime(now.DateTime);
        if(business is null||relation?.Id!=watch.CustomerRelationshipId||watch.Date<today||watch.Date==today&&watch.Start<=TimeOnly.FromDateTime(now.DateTime))
        {
            watch.IsActive=false;await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return 0;
        }
        if(await db.ReminderPreferences.AsNoTracking().AnyAsync(p=>p.CustomerRelationshipId==watch.CustomerRelationshipId&&!p.Enabled,ct))return 0;
        var service=await db.BusinessServices.AsNoTracking().SingleOrDefaultAsync(s=>s.Id==watch.BusinessServiceId&&s.BusinessId==watch.BusinessId&&s.IsActive,ct);
        if(service is null||!await engine.Available(business,watch.CustomerAccountId,new(watch.Date,watch.Start,watch.End),null,ct,true,service.DurationMinutes))return 0;
        // The alert does not book or hold the slot and is a one-shot opt-in.
        var message=$"ظرفیت خدمت {service.Name} در {watch.Date.ToString("yyyy/MM/dd",CultureInfo.GetCultureInfo("fa-IR"))} ساعت {watch.Start.ToString("HH:mm",CultureInfo.InvariantCulture)} باز شد.";
        db.Notifications.Add(new Notification{Id=Guid.NewGuid(),RecipientAccountId=watch.CustomerAccountId,BusinessId=watch.BusinessId,SourceKey="capacity:"+watch.Id.ToString("N"),
            Kind="capacity_open",Message=message,CreatedUtc=clock.GetUtcNow()});
        watch.IsActive=false;watch.FulfilledUtc=clock.GetUtcNow();await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return 1;
    }
}
