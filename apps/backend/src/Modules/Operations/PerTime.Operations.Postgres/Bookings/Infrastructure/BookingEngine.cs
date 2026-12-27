using Microsoft.EntityFrameworkCore;
using PerTime.Operations;

namespace PerTime.Operations.Postgres;

public enum BookingOutcome { Saved, NotFound, Invalid, Conflict }
public sealed record BookingChange(Guid Customer, Guid Provider);
public sealed record BookingResult(BookingOutcome Outcome, Guid? BookingId = null, BookingChange? Change = null);
public sealed record BookingSlot(DateOnly Date, TimeOnly Start, TimeOnly End);
public sealed record BookingServiceOption(Guid Id,string Name,int? DurationMinutes=null);
public sealed record BookingInterval(int Weekday,int Ordinal,TimeOnly Start,TimeOnly End);
public sealed record BookingOptions(int Capacity,List<BookingServiceOption> Services,List<BookingInterval> WorkIntervals,List<DateOnly> Holidays,bool IsMuted,int SlotMinutes);

public sealed class BookingEngine(OperationsDbContext db, TenantScope tenant, TimeProvider clock)
{
    public async Task<BookingOptions?> OptionsAsync(Guid account, Guid businessId, CancellationToken ct)
    {
        var business = await tenant.CustomerBusinesses(account).SingleOrDefaultAsync(b => b.Id == businessId, ct);
        if (business is null) return null;
        return new(business.BookingCapacity,
            await db.BusinessServices.AsNoTracking().Where(s => s.BusinessId == businessId && s.IsActive)
                .OrderBy(s => s.Name).Select(s => new BookingServiceOption(s.Id,s.Name,s.DurationMinutes)).ToListAsync(ct),
            await db.WorkIntervals.AsNoTracking().Where(i => i.BusinessId == businessId && i.IsActive).OrderBy(i => i.Weekday).ThenBy(i => i.Ordinal).Select(i=>new BookingInterval(i.Weekday,i.Ordinal,i.Start,i.End)).ToListAsync(ct),
            await db.Holidays.AsNoTracking().Where(h => h.BusinessId == businessId && h.IsActive).Select(h=>h.Date).Order().ToListAsync(ct),
            await tenant.MutedBusinesses(account).ContainsAsync(businessId,ct),business.BookingSlotMinutes);
    }

    public async Task<IReadOnlyList<AvailableBookingInterval>?> AvailabilityAsync(Guid account,Guid businessId,DateOnly date,Guid? exclude,CancellationToken ct,bool slots=false,Guid? serviceId=null)
    {
        var business=await tenant.CustomerBusinesses(account).SingleOrDefaultAsync(b=>b.Id==businessId,ct);
        if(business is null)return null;
        if(exclude is Guid bookingId)
        {
            var excluded=await tenant.CustomerBookings(account,businessId).SingleOrDefaultAsync(b=>b.Id==bookingId&&(b.Status=="pending"||b.Status=="accepted"),ct);
            if(excluded is null||serviceId.HasValue&&serviceId.Value!=excluded.BusinessServiceId)return null;
            serviceId??=excluded.BusinessServiceId;
        }
        int? duration=null;
        if(serviceId is Guid requestedService)
        {
            var service=await db.BusinessServices.AsNoTracking().SingleOrDefaultAsync(s=>s.Id==requestedService&&s.BusinessId==businessId&&s.IsActive,ct);
            if(service is null)return null;
            duration=service.DurationMinutes;
        }
        var now=TimeZoneInfo.ConvertTime(clock.GetUtcNow(),TimeZoneInfo.FindSystemTimeZoneById("Asia/Tehran"));
        var today=DateOnly.FromDateTime(now.DateTime);
        if(date<today||date.Year>2100||await db.Holidays.AnyAsync(h=>h.BusinessId==businessId&&h.Date==date&&h.IsActive,ct))return [];
        var weekday=((int)date.DayOfWeek+1)%7;
        var windows=await db.WorkIntervals.AsNoTracking().Where(i=>i.BusinessId==businessId&&i.IsActive&&i.Weekday==weekday)
            .Select(i=>new{i.Start,i.End}).ToListAsync(ct);
        var active=db.Bookings.AsNoTracking().Where(b=>b.Id!=exclude&&b.Date==date&&(b.Status=="pending"||b.Status=="accepted"));
        var businessBookings=await active.Where(b=>b.BusinessId==businessId).Select(b=>new{b.Start,b.End}).ToListAsync(ct);
        var ownBookings=await active.Where(b=>db.CustomerRelationships.Any(r=>r.Id==b.CustomerRelationshipId&&r.CustomerAccountId==account))
            .Select(b=>new{b.Start,b.End}).ToListAsync(ct);
        var free=BookingAvailability.FreeIntervals(windows.Select(i=>(i.Start,i.End)),businessBookings.Select(i=>(i.Start,i.End)),
            ownBookings.Select(i=>(i.Start,i.End)),business.BookingCapacity,date==today?now.Hour*60+now.Minute+1:0);
        return slots?BookingAvailability.Slots(windows.Select(i=>(i.Start,i.End)),free,business.BookingSlotMinutes,duration):free;
    }

    internal async Task LockAccount(Guid account,CancellationToken ct) =>
        _ = await db.Accounts.FromSql($"SELECT * FROM pertime.accounts WHERE \"Id\"={account} FOR UPDATE").AsNoTracking().ToListAsync(ct);

    internal async Task<Business?> LockBusiness(Guid business,CancellationToken ct) =>
        (await db.Businesses.FromSql($"SELECT * FROM pertime.businesses WHERE \"Id\"={business} FOR UPDATE").AsNoTracking().ToListAsync(ct)).SingleOrDefault();

    internal async Task<CustomerRelationship?> LockRelationship(Guid account,Guid business,CancellationToken ct)
    {
        var rows=await db.CustomerRelationships.FromSql($"""
            SELECT * FROM pertime.customer_relationships r WHERE r."CustomerAccountId"={account} AND r."BusinessId"={business}
            AND r."ConsentState"='granted' AND r."ConsentedUtc" IS NOT NULL
            AND EXISTS (SELECT 1 FROM pertime.accounts a WHERE a."Id"={account} AND a."Mobile"=r."Mobile")
            AND EXISTS (SELECT 1 FROM pertime.account_roles a WHERE a."AccountId"={account} AND a."Role"='customer')
            FOR UPDATE
            """).AsNoTracking().ToListAsync(ct);
        return rows.SingleOrDefault();
    }

    private static bool Active(string status)=>status is "pending" or "accepted";

    internal async Task<bool> ValidScheduleSlot(Business business,BookingSlot slot,CancellationToken ct,bool enforceSlot=false,int? durationMinutes=null)
    {
        var now=TimeZoneInfo.ConvertTime(clock.GetUtcNow(),TimeZoneInfo.FindSystemTimeZoneById("Asia/Tehran"));
        var today=DateOnly.FromDateTime(now.DateTime);
        if(slot.Date<today||slot.Date.Year>2100||slot.Start>=slot.End||
           (slot.Date==today&&slot.Start<=TimeOnly.FromDateTime(now.DateTime)))return false;
        // Calendar schedule uses Saturday=0 as the approved existing Persian UI.
        var weekday=((int)slot.Date.DayOfWeek+1)%7;
        if(await db.Holidays.AnyAsync(h=>h.BusinessId==business.Id&&h.Date==slot.Date&&h.IsActive,ct)||
           !await db.WorkIntervals.AnyAsync(i=>i.BusinessId==business.Id&&i.IsActive&&i.Weekday==weekday&&i.Start<=slot.Start&&i.End>=slot.End,ct))return false;
        if(enforceSlot)
        {
            var windows=await db.WorkIntervals.AsNoTracking().Where(i=>i.BusinessId==business.Id&&i.IsActive&&i.Weekday==weekday).Select(i=>new{i.Start,i.End}).ToListAsync(ct);
            if(!windows.Any(i=>BookingAvailability.IsSlot(i.Start,i.End,slot.Start,slot.End,business.BookingSlotMinutes,durationMinutes)))return false;
        }
        return true;
    }

    internal async Task<bool> Available(Business business,Guid customer,BookingSlot slot,Guid? exclude,CancellationToken ct,bool enforceSlot=false,int? durationMinutes=null)
    {
        if(!await ValidScheduleSlot(business,slot,ct,enforceSlot,durationMinutes))return false;
        var active=db.Bookings.AsNoTracking().Where(b=>b.Id!=exclude&&b.Date==slot.Date&&
            (b.Status=="pending"||b.Status=="accepted")&&b.Start<slot.End&&b.End>slot.Start);
        if(await active.AnyAsync(b=>db.CustomerRelationships.Any(r=>r.Id==b.CustomerRelationshipId&&r.CustomerAccountId==customer),ct))return false;
        var intersect=await active.Where(b=>b.BusinessId==business.Id).Select(b=>new{b.Start,b.End}).ToListAsync(ct);
        return BookingCapacity.Peak(intersect.Select(i=>(i.Start<slot.Start?slot.Start:i.Start,i.End>slot.End?slot.End:i.End)).Append((slot.Start,slot.End)))<=business.BookingCapacity;
    }

    public async Task<BookingResult> CreateAsync(Guid account,Guid businessId,Guid service,BookingSlot slot,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        // All capacity mutations acquire account then business lock in this order; concurrent
        // cross-business requests cannot double-book one global customer.
        await LockAccount(account,ct);
        var business=await LockBusiness(businessId,ct);
        var relationship=await LockRelationship(account,businessId,ct);
        var offer=await db.BusinessServices.AsNoTracking().SingleOrDefaultAsync(s=>s.Id==service&&s.BusinessId==businessId&&s.IsActive,ct);
        if(business is null||relationship is null||offer is null)return new(BookingOutcome.NotFound);
        if(!await Available(business,account,slot,null,ct,true,offer.DurationMinutes))return new(BookingOutcome.Conflict);
        var booking=new Booking{Id=Guid.NewGuid(),BusinessId=businessId,CustomerRelationshipId=relationship.Id,BusinessServiceId=service,
            Date=slot.Date,Start=slot.Start,End=slot.End,Status="pending",CreatedUtc=clock.GetUtcNow()};
        db.Bookings.Add(booking);RecordChange(booking,account,business,account,"created");await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
        return new(BookingOutcome.Saved,booking.Id,new(account,business.OwnerAccountId));
    }

    public async Task<BookingResult> ChangeAsync(Guid actor,bool provider,Guid businessId,Guid bookingId,string action,BookingSlot? slot,CancellationToken ct)
    {
        if(provider && action is not ("accepted" or "rejected" or "cancelled") ||
            !provider && action is not ("cancelled" or "rescheduled") || action=="rescheduled"&&slot is null)return new(BookingOutcome.Invalid);
        // An initial scoped lookup identifies the customer account solely to establish lock order.
        var scoped=provider?tenant.ProviderBookings(actor,businessId):tenant.CustomerBookings(actor,businessId);
        var customer=await (from b in scoped.Where(b=>b.Id==bookingId)
            join r in db.CustomerRelationships.AsNoTracking() on b.CustomerRelationshipId equals r.Id
            select r.CustomerAccountId).SingleOrDefaultAsync(ct);
        if(customer is null)return new(BookingOutcome.NotFound);
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        await LockAccount(customer.Value,ct);
        var business=await LockBusiness(businessId,ct);
        var relation=await LockRelationship(customer.Value,businessId,ct);
        if(business is null||relation is null||provider&&!await tenant.OwnedBusinesses(actor).AnyAsync(b=>b.Id==businessId,ct)||
           !provider&&customer!=actor)return new(BookingOutcome.NotFound);
        var row=await db.Bookings.SingleOrDefaultAsync(b=>b.Id==bookingId&&b.BusinessId==businessId&&b.CustomerRelationshipId==relation.Id,ct);
        if(row is null)return new(BookingOutcome.NotFound);
        if(row.Status==action)return new(BookingOutcome.Saved,row.Id);
        if(!Active(row.Status)||provider&&action!="cancelled"&&row.Status!="pending")return new(BookingOutcome.Conflict);
        if(action is "rescheduled" or "accepted")
        {
            // Existing pending bookings may still be honored after the service is deactivated;
            // only rescheduling a future slot requires the service to remain offered.
            int? duration=null;
            if(action=="rescheduled")
            {
                var offer=await db.BusinessServices.AsNoTracking().SingleOrDefaultAsync(s=>s.Id==row.BusinessServiceId&&s.BusinessId==businessId&&s.IsActive,ct);
                if(offer is null)return new(BookingOutcome.Conflict);
                duration=offer.DurationMinutes;
            }
            var proposed=slot??new BookingSlot(row.Date,row.Start,row.End);
            if(!await Available(business,customer.Value,proposed,row.Id,ct,action=="rescheduled",duration))return new(BookingOutcome.Conflict);
            if(action=="rescheduled"){row.Date=proposed.Date;row.Start=proposed.Start;row.End=proposed.End;row.Status="pending";}
            else row.Status="accepted";
        }
        else row.Status=action;
        RecordChange(row,actor,business,customer.Value,action);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
        return new(BookingOutcome.Saved,row.Id,new(customer.Value,business.OwnerAccountId));
    }

    // Append the audit event and durable notices inside the same transaction as the booking.
    // The socket only invalidates a read model after a successful commit; it is not the source of truth.
    private void RecordChange(Booking row, Guid actor, Business business, Guid customer, string action)
    {
        var changed = new BookingEvent { Id=Guid.NewGuid(), BookingId=row.Id, ActorAccountId=actor,
            Action=action, Date=row.Date, Start=row.Start, End=row.End, CreatedUtc=clock.GetUtcNow() };
        db.BookingEvents.Add(changed);
        void Notice(Guid account, string role) => db.Notifications.Add(new Notification {
            Id=Guid.NewGuid(), RecipientAccountId=account, BusinessId=row.BusinessId,
            SourceKey=$"booking:{changed.Id}:{role}", Kind=BookingNotification.Kind(role,action),
            Message=BookingNotification.Message(business.Name,action), CreatedUtc=changed.CreatedUtc });
        // The customer's own successful create response already confirms the request.
        // Status changes are durable for both roles even if neither socket is online.
        if(action!="created") Notice(customer,"customer");
        Notice(business.OwnerAccountId,"provider");
    }

    public async Task<BookingOutcome> SetCapacityAsync(Guid owner,Guid businessId,int capacity,CancellationToken ct)
    {
        if(capacity is <1 or >100)return BookingOutcome.Invalid;
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        if(await LockBusiness(businessId,ct) is null||!await tenant.OwnedBusinesses(owner).AnyAsync(b=>b.Id==businessId,ct))return BookingOutcome.NotFound;
        var today=DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(),TimeZoneInfo.FindSystemTimeZoneById("Asia/Tehran")).DateTime);
        var future=await db.Bookings.AsNoTracking().Where(b=>b.BusinessId==businessId&&b.Date>=today&&(b.Status=="pending"||b.Status=="accepted"))
            .Select(b=>new{b.Date,b.Start,b.End}).ToListAsync(ct);
        if(future.GroupBy(b=>b.Date).Any(day=>BookingCapacity.Peak(day.Select(b=>(b.Start,b.End)))>capacity))return BookingOutcome.Conflict;
        await db.Businesses.Where(b=>b.Id==businessId&&b.OwnerAccountId==owner).ExecuteUpdateAsync(set=>set.SetProperty(b=>b.BookingCapacity,capacity),ct);
        await tx.CommitAsync(ct);return BookingOutcome.Saved;
    }
}
