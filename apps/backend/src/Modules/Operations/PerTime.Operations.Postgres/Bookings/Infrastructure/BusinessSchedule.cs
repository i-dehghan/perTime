using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PerTime.Operations;

namespace PerTime.Operations.Postgres;

public sealed class BusinessSchedule(OperationsDbContext db,TenantScope tenant,TimeProvider clock) : IBusinessSchedule
{
    public async Task<WorkSchedule?> ReadAsync(Guid owner,Guid business,CancellationToken ct)
    {
        var site=await tenant.OwnedBusinesses(owner).SingleOrDefaultAsync(b=>b.Id==business,ct);
        if(site is null)return null;
        var intervals=await db.WorkIntervals.AsNoTracking().Where(i=>i.BusinessId==business&&i.IsActive).ToListAsync(ct);
        var holidays=await db.Holidays.AsNoTracking().Where(h=>h.BusinessId==business&&h.IsActive).Select(h=>h.Date).Order().ToArrayAsync(ct);
        var days=Enumerable.Range(0,7).Select(day=>{
            var first=intervals.SingleOrDefault(i=>i.Weekday==day&&i.Ordinal==1);
            var second=intervals.SingleOrDefault(i=>i.Weekday==day&&i.Ordinal==2);
            return new ScheduleDay(first!=null,Format(first?.Start,"09:00"),Format(first?.End,"13:00"),second!=null,Format(second?.Start,"15:00"),Format(second?.End,"18:00"));
        }).ToArray();
        return new(days,holidays,site.BookingSlotMinutes);
    }

    private static string Format(TimeOnly? time,string fallback)=>time?.ToString("HH:mm",CultureInfo.InvariantCulture)??fallback;
    public async Task<BookingOutcome> SaveAsync(Guid owner,Guid business,WorkSchedule schedule,CancellationToken ct)
    {
        if(!WorkScheduleRules.Normalize(schedule,out var proposed)||schedule.SlotMinutes is int minutes&&!BookingAvailability.ValidDuration(minutes))return BookingOutcome.Invalid;
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        // Same lock as booking creation and capacity changes: never change availability
        // underneath a concurrent reservation or strand an existing future active booking.
        var locked=await db.Businesses.FromSql($"SELECT * FROM pertime.businesses WHERE \"Id\"={business} FOR UPDATE").AsNoTracking().ToListAsync(ct);
        if(locked.Count==0||!await tenant.OwnedBusinesses(owner).AnyAsync(b=>b.Id==business,ct))return BookingOutcome.NotFound;
        var today=DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(),TimeZoneInfo.FindSystemTimeZoneById("Asia/Tehran")).DateTime);
        var future=await db.Bookings.AsNoTracking().Where(b=>b.BusinessId==business&&b.Date>=today&&(b.Status=="pending"||b.Status=="accepted"))
            .Select(b=>new{b.Date,b.Start,b.End}).ToListAsync(ct);
        if(future.Any(b=>!WorkScheduleRules.Covers(b.Date,b.Start,b.End,schedule.Holidays,proposed)))
            return BookingOutcome.Conflict;

        var existing=await db.WorkIntervals.Where(i=>i.BusinessId==business).ToListAsync(ct);
        foreach(var old in existing)
        {
            var updated=proposed.SingleOrDefault(i=>i.Day==old.Weekday&&i.Ordinal==old.Ordinal);
            if(updated.Ordinal==0)old.IsActive=false;
            else{old.Start=updated.Start;old.End=updated.End;old.IsActive=true;}
        }
        foreach(var p in proposed.Where(p=>!existing.Any(i=>i.Weekday==p.Day&&i.Ordinal==p.Ordinal)))
            db.WorkIntervals.Add(new WorkInterval{Id=Guid.NewGuid(),BusinessId=business,Weekday=p.Day,Ordinal=p.Ordinal,Start=p.Start,End=p.End,IsActive=true});
        var oldHolidays=await db.Holidays.Where(h=>h.BusinessId==business).ToListAsync(ct);
        foreach(var h in oldHolidays)h.IsActive=schedule.Holidays.Contains(h.Date);
        foreach(var day in schedule.Holidays.Where(d=>!oldHolidays.Any(h=>h.Date==d)))db.Holidays.Add(new Holiday{BusinessId=business,Date=day,IsActive=true});
        if(schedule.SlotMinutes is int configured)await db.Businesses.Where(b=>b.Id==business).ExecuteUpdateAsync(set=>set.SetProperty(b=>b.BookingSlotMinutes,configured),ct);
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return BookingOutcome.Saved;
    }
}
