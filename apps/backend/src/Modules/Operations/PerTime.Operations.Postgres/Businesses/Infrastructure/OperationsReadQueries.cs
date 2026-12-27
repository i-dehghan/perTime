using Microsoft.EntityFrameworkCore;
using PerTime.Operations;

namespace PerTime.Operations.Postgres;

/// <summary>Query adapter composes tenant-scoped EF projections across operational modules.</summary>
public sealed class OperationsReadQueries(TenantScope scope) : IOperationsReadQueries
{
    public Task<bool> IsVisibleAsync(Guid account,Guid businessId,bool customer,CancellationToken ct) =>
        (customer ? scope.CustomerBusinesses(account) : scope.OwnedBusinesses(account)).AnyAsync(b => b.Id == businessId, ct);

    public Task<List<BusinessView>> ProviderBusinessesAsync(Guid account,int skip,int take,CancellationToken ct) =>
        scope.OwnedBusinesses(account).OrderBy(b => b.Name).ThenBy(b => b.Id).Skip(skip).Take(take)
            .Select(b => new BusinessView(b.Id, b.Name, b.CategoryId, b.Province, b.City, b.Address, b.BookingCapacity, scope.Categories.Where(c => c.Id == b.CategoryId).Select(c => c.Name).FirstOrDefault(), false, scope.BusinessPhotoIds.Contains(b.Id),scope.Categories.Where(c=>c.Id==b.CategoryId).Select(c=>(Guid?)(c.ParentId??c.Id)).FirstOrDefault(),scope.Categories.Where(c=>c.Id==b.CategoryId).Select(c=>scope.Categories.Where(p=>p.Id==c.ParentId).Select(p=>p.Name).FirstOrDefault()??c.Name).FirstOrDefault(),false,b.Latitude,b.Longitude)).ToListAsync(ct);

    public Task<List<BusinessView>> CustomerBusinessesAsync(Guid account,int skip,int take,CancellationToken ct) =>
        scope.CustomerBusinesses(account).OrderBy(b => b.Name).ThenBy(b => b.Id).Skip(skip).Take(take)
            .Select(b => new BusinessView(b.Id, b.Name, b.CategoryId, b.Province, b.City, b.Address, b.BookingCapacity, scope.Categories.Where(c => c.Id == b.CategoryId).Select(c => c.Name).FirstOrDefault(), scope.SavedBusinesses(account).Any(s=>s.BusinessId==b.Id),scope.BusinessPhotoIds.Contains(b.Id),scope.Categories.Where(c=>c.Id==b.CategoryId).Select(c=>(Guid?)(c.ParentId??c.Id)).FirstOrDefault(),scope.Categories.Where(c=>c.Id==b.CategoryId).Select(c=>scope.Categories.Where(p=>p.Id==c.ParentId).Select(p=>p.Name).FirstOrDefault()??c.Name).FirstOrDefault(),scope.MutedBusinesses(account).Contains(b.Id),b.Latitude,b.Longitude)).ToListAsync(ct);

    public Task<List<CustomerView>> ProviderCustomersAsync(Guid account,Guid businessId,int skip,int take,CancellationToken ct) =>
        scope.ProviderCustomers(account, businessId).OrderBy(r => r.DisplayName).ThenBy(r => r.Id).Skip(skip).Take(take)
            .Select(r => new CustomerView(r.Id, r.DisplayName, r.Mobile)).ToListAsync(ct);

    public Task<List<ProviderVisitView>> ProviderVisitsAsync(Guid account,Guid businessId,int skip,int take,CancellationToken ct) =>
        scope.ProviderVisits(account, businessId).OrderByDescending(v => v.VisitedOn).ThenBy(v => v.Id).Skip(skip).Take(take)
            .Select(v => new ProviderVisitView(v.Id, v.CustomerRelationshipId, v.ServiceName, v.VisitedOn, v.ProviderDue, v.Note)).ToListAsync(ct);

    public Task<List<CustomerVisitView>> CustomerVisitsAsync(Guid account,Guid businessId,int skip,int take,CancellationToken ct) =>
        scope.CustomerVisits(account, businessId).OrderByDescending(v => v.VisitedOn).ThenBy(v => v.Id).Skip(skip).Take(take)
            .Select(v => new CustomerVisitView(v.Id, v.ServiceName, v.VisitedOn, v.BaseDue, v.ProviderDue,v.VisitedAtUtc,v.BaseDueAtUtc,v.ProviderDueAtUtc)).ToListAsync(ct);

    public Task<List<ProviderBookingView>> ProviderBookingsAsync(Guid account,Guid businessId,int skip,int take,CancellationToken ct) =>
        (from v in scope.ProviderBookings(account, businessId)
            join s in scope.ProviderServices(account,businessId) on v.BusinessServiceId equals s.Id
            join r in scope.ProviderCustomers(account,businessId) on v.CustomerRelationshipId equals r.Id
            orderby v.Date descending, v.Id
            select new ProviderBookingView(v.Id, v.CustomerRelationshipId, v.BusinessServiceId, s.Name, r.DisplayName, v.Date, v.Start, v.End, v.Status)).Skip(skip).Take(take).ToListAsync(ct);

    public Task<List<CustomerBookingView>> CustomerBookingsAsync(Guid account,Guid businessId,int skip,int take,CancellationToken ct) =>
        (from v in scope.CustomerBookings(account, businessId)
            join s in scope.CustomerServices(account,businessId) on v.BusinessServiceId equals s.Id
            orderby v.Date descending, v.Id
            select new CustomerBookingView(v.Id, v.BusinessServiceId, s.Name, v.Date, v.Start, v.End, v.Status)).Skip(skip).Take(take).ToListAsync(ct);
}
