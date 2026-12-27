using Microsoft.EntityFrameworkCore;
using PerTime.Operations;
using PerTime.Operations.Bookings.Application;
using PerTime.Operations.Bookings.Domain;
using PerTime.Operations.Postgres;

internal static class RecentBookingChecks
{
    internal static async Task Run(OperationsDbContext db, TenantScope tenant, Account customer, Account other,
        Business business, BusinessService service, TimeProvider clock)
    {
        var midnight=RecentBookingWindow.At(new DateTimeOffset(2026,1,1,21,0,0,TimeSpan.Zero));
        if(midnight.Through!=new DateOnly(2026,1,2)||midnight.From!=new DateOnly(2025,12,27))
            throw new Exception("Recent booking window must follow Tehran midnight.");
        var window=RecentBookingWindow.At(clock.GetUtcNow());
        await using var tx=await db.Database.BeginTransactionAsync();
        var own=await tenant.CustomerRelationships(customer.Id).SingleAsync(r=>r.BusinessId==business.Id);
        var foreign=await tenant.CustomerRelationships(other.Id).SingleAsync(r=>r.BusinessId==business.Id);
        Booking Make(Guid relationship,DateOnly date,int hour,string status)=>new(){
            Id=Guid.NewGuid(),BusinessId=business.Id,BusinessServiceId=service.Id,CustomerRelationshipId=relationship,
            Date=date,Start=new TimeOnly(hour,0),End=new TimeOnly(hour+1,0),Status=status,CreatedUtc=clock.GetUtcNow()};
        var first=Make(own.Id,window.From,9,"accepted");
        var latest=Make(own.Id,window.Through,10,"cancelled");
        var earlier=Make(own.Id,window.From.AddDays(-1),9,"accepted");
        var future=Make(own.Id,window.Through.AddDays(1),9,"pending");
        var otherBooking=Make(foreign.Id,window.Through,11,"accepted");
        db.AddRange(first,latest,earlier,future,otherBooking);await db.SaveChangesAsync();
        var query=new RecentCustomerBookings(new RecentBookingReadStore(db,tenant,customer.Id),clock);
        var result=await query.ReadAsync(1,default);
        if(!result.Items.Select(r=>r.Id).SequenceEqual(new[]{latest.Id.ToString(),first.Id.ToString()})||
           result.HasMore||result.Items[0].Status!="cancelled")
            throw new Exception("Recent booking ordering, inclusive boundary or customer isolation failed.");
        await db.CustomerRelationships.Where(r=>r.Id==own.Id).ExecuteUpdateAsync(set=>set.SetProperty(r=>r.ConsentState,"revoked"));
        if((await query.ReadAsync(1,default)).Items.Count!=0)
            throw new Exception("Revoked relationship still exposed recent bookings.");
        await tx.RollbackAsync();db.ChangeTracker.Clear();
        Console.WriteLine("Recent bookings: Tehran midnight, seven-day bounds, statuses, tenant isolation and revocation passed.");
    }
}
