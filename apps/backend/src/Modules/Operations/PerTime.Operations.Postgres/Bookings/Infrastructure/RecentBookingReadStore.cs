using Microsoft.EntityFrameworkCore;
using PerTime.Operations.Bookings.Application;
using PerTime.Operations.Bookings.Domain;

namespace PerTime.Operations.Postgres;

/// <summary>Read-side adapter. The customer is resolved from the verified session, never request data.</summary>
public sealed class RecentBookingReadStore(OperationsDbContext db, TenantScope tenant, Guid customer) : IRecentBookingReadStore
{
    public async Task<List<RecentBookingItem>> FindAsync(RecentBookingWindow window, int skip, int take, CancellationToken ct)
    {
        var rows = await (from booking in db.Bookings.AsNoTracking()
            where booking.Date >= window.From && booking.Date <= window.Through &&
                tenant.CustomerRelationships(customer).Any(r => r.Id == booking.CustomerRelationshipId && r.BusinessId == booking.BusinessId)
            join business in tenant.CustomerBusinesses(customer) on booking.BusinessId equals business.Id
            join service in db.BusinessServices.AsNoTracking() on new { Id = booking.BusinessServiceId, booking.BusinessId } equals new { service.Id, service.BusinessId }
            orderby booking.Date descending, booking.Start descending, booking.Id descending
            select new { booking.Id, booking.BusinessId, BusinessName = business.Name, ServiceName = service.Name,
                booking.Date, booking.Start, booking.End, booking.Status }).Skip(skip).Take(take).ToListAsync(ct);
        return rows.Select(r => new RecentBookingItem(r.Id.ToString(), r.BusinessId.ToString(), r.BusinessName,
            r.ServiceName, r.Date, r.Start, r.End, r.Status)).ToList();
    }
}

public sealed class RecentBookingReadStoreFactory(OperationsDbContext db,TenantScope scope) : IRecentBookingReadStoreFactory
{
    public IRecentBookingReadStore ForCustomer(Guid account) => new RecentBookingReadStore(db,scope,account);
}
