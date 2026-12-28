using Microsoft.EntityFrameworkCore;
using PerTime.Operations;

namespace PerTime.Operations.Postgres;

/// <summary>Composable server-side row scopes. The account ID comes from a validated session,
/// never a caller-selected tenant or account. A relationship must match the verified global
/// account and have active consent to expose customer data.</summary>
public sealed class TenantScope(OperationsDbContext db)
{
    public IQueryable<ServiceCategory> Categories => db.Categories.AsNoTracking();
    public IQueryable<Guid> BusinessPhotoIds => db.BusinessPhotos.AsNoTracking().Select(p=>p.BusinessId);

    public IQueryable<Business> OwnedBusinesses(Guid providerId) =>
        db.Businesses.AsNoTracking().Where(b => b.OwnerAccountId == providerId &&
            db.AccountRoles.Any(role => role.AccountId == providerId && role.Role == "provider"));

    private IQueryable<CustomerRelationship> GrantedRelationships =>
        db.CustomerRelationships.AsNoTracking().Where(r => r.ConsentState == "granted" &&
            r.ConsentedUtc != null && r.CustomerAccountId != null &&
            db.Accounts.Any(a => a.Id == r.CustomerAccountId && a.Mobile == r.Mobile) &&
            db.AccountRoles.Any(role => role.AccountId == r.CustomerAccountId && role.Role == "customer"));

    public IQueryable<CustomerRelationship> ProviderCustomers(Guid providerId, Guid businessId) =>
        GrantedRelationships.Where(r => r.BusinessId == businessId &&
            OwnedBusinesses(providerId).Any(b => b.Id == r.BusinessId));

    public IQueryable<CustomerRelationship> OwnConsentRequests(Guid customerId)=>
        db.CustomerRelationships.AsNoTracking().Where(r=>(r.CustomerAccountId==null||r.CustomerAccountId==customerId)&&
            db.Accounts.Any(a=>a.Id==customerId&&a.Mobile==r.Mobile)&&
            db.AccountRoles.Any(role=>role.AccountId==customerId&&role.Role=="customer"));
    public IQueryable<CustomerRelationship> CustomerRelationships(Guid customerId) =>
        GrantedRelationships.Where(r => r.CustomerAccountId == customerId);

    public IQueryable<CustomerSavedBusiness> SavedBusinesses(Guid customerId) =>
        db.CustomerSavedBusinesses.AsNoTracking().Where(s=>s.AccountId==customerId&&s.IsSaved&&
            CustomerBusinesses(customerId).Any(b=>b.Id==s.BusinessId));

    public IQueryable<Guid> MutedBusinesses(Guid customerId) =>
        CustomerRelationships(customerId).Where(r=>db.ReminderPreferences.Any(p=>p.CustomerRelationshipId==r.Id&&!p.Enabled)).Select(r=>r.BusinessId);

    public IQueryable<Business> CustomerBusinesses(Guid customerId) =>
        db.Businesses.AsNoTracking().Where(b => CustomerRelationships(customerId).Any(r => r.BusinessId == b.Id));

    // Only the discovery projection may use this wider scope. Private customer data,
    // uploaded photos, bookings and preferences continue to use CustomerBusinesses.
    // A configured category and a current provider role represent a registered business.
    public IQueryable<Business> ExploreBusinesses(Guid customerId) =>
        db.Businesses.AsNoTracking().Where(b => CustomerBusinesses(customerId).Any(m => m.Id == b.Id) ||
            (db.AccountRoles.Any(r => r.AccountId == b.OwnerAccountId && r.Role == "provider") &&
             db.Categories.Any(c => c.Id == b.CategoryId && c.IsActive &&
                (c.ParentId == null || db.Categories.Any(p => p.Id == c.ParentId && p.IsActive)))));

    public IQueryable<ServiceVisit> ProviderVisits(Guid providerId, Guid businessId) =>
        db.Visits.AsNoTracking().Where(v => v.BusinessId == businessId &&
            ProviderCustomers(providerId, businessId).Any(r => r.Id == v.CustomerRelationshipId));

    public IQueryable<ServiceVisit> CustomerVisits(Guid customerId) =>
        db.Visits.AsNoTracking().Where(v => CustomerRelationships(customerId).Any(r =>
            r.BusinessId == v.BusinessId && r.Id == v.CustomerRelationshipId));

    public IQueryable<ServiceVisit> CustomerVisits(Guid customerId, Guid businessId) =>
        CustomerVisits(customerId).Where(v => v.BusinessId == businessId);

    internal IQueryable<ServiceVisit> ReminderVisits() =>
        db.Visits.AsNoTracking().Where(v => GrantedRelationships.Any(r =>
            r.Id == v.CustomerRelationshipId && r.BusinessId == v.BusinessId &&
            (db.ReminderPreferences.Any(p => p.CustomerRelationshipId == r.Id && p.Enabled&&(p.LeadDays!=null||db.PlatformSettings.Any(s=>s.Id==1)))||
             !db.ReminderPreferences.Any(p=>p.CustomerRelationshipId==r.Id)&&db.PlatformSettings.Any(s=>s.Id==1))));

    public IQueryable<BusinessService> ProviderServices(Guid provider, Guid businessId) =>
        db.BusinessServices.AsNoTracking().Where(s => s.BusinessId == businessId && OwnedBusinesses(provider).Any(b => b.Id == s.BusinessId));

    public IQueryable<BusinessService> CustomerServices(Guid customer, Guid businessId) =>
        db.BusinessServices.AsNoTracking().Where(s => s.BusinessId == businessId && CustomerBusinesses(customer).Any(b => b.Id == s.BusinessId));

    public IQueryable<Booking> ProviderBookings(Guid providerId, Guid businessId) =>
        db.Bookings.AsNoTracking().Where(v => v.BusinessId == businessId &&
            ProviderCustomers(providerId, businessId).Any(r => r.Id == v.CustomerRelationshipId));

    public IQueryable<Booking> CustomerBookings(Guid customerId, Guid businessId) =>
        db.Bookings.AsNoTracking().Where(v => v.BusinessId == businessId &&
            CustomerRelationships(customerId).Any(r => r.BusinessId == businessId && r.Id == v.CustomerRelationshipId));
}
