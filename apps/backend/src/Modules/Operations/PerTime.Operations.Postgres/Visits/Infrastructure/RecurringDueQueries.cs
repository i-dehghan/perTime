using Microsoft.EntityFrameworkCore;
using PerTime.Operations;

namespace PerTime.Operations.Postgres;

public sealed record RecurringObligation(Guid VisitId, Guid BusinessId, Guid RelationshipId,
    Guid ServiceId, string ServiceName, DateOnly VisitedOn, DateOnly BaseDue, DateOnly ProviderDue,
    DateOnly SuggestedDue, DateOnly EffectiveDue, bool RemindersEnabled, int? LeadDays, int Weekdays,
    DateOnly? CustomerOverride,string? RecurrenceUnit=null,int? RecurrenceCount=null,
    DateTimeOffset? VisitedAtUtc=null,DateTimeOffset? BaseDueAtUtc=null,DateTimeOffset? ProviderDueAtUtc=null,
    DateTimeOffset? SuggestedDueAtUtc=null,DateTimeOffset? EffectiveDueAtUtc=null);

public sealed class RecurringDueQueries(OperationsDbContext db, TenantScope tenant)
{
    public Task<List<RecurringObligation>> ForCustomer(Guid accountId, int skip, int take, CancellationToken ct) =>
        Read(tenant.CustomerVisits(accountId), skip, take, ct);

    public Task<List<RecurringObligation>> ForCustomer(Guid accountId, Guid businessId, int skip, int take, CancellationToken ct) =>
        Read(tenant.CustomerVisits(accountId, businessId), skip, take, ct);

    public Task<List<RecurringObligation>> ForProvider(Guid accountId, Guid businessId, int skip, int take, CancellationToken ct) =>
        Read(tenant.ProviderVisits(accountId, businessId), skip, take, ct);

    internal Task<List<RecurringObligation>> ForWorker(DateOnly? afterDue, Guid afterId, int take, CancellationToken ct) =>
        Read(tenant.ReminderVisits(), 0, take, ct, afterDue, afterId);

    internal async Task<RecurringObligation?> ForCustomerVisit(Guid accountId, Guid businessId, Guid visitId, CancellationToken ct) =>
        (await Read(tenant.CustomerVisits(accountId,businessId),0,1,ct,visitId:visitId)).SingleOrDefault();

    private async Task<List<RecurringObligation>> Read(IQueryable<ServiceVisit> scopedVisits, int skip, int take, CancellationToken ct,
        DateOnly? afterDue=null, Guid afterId=default, Guid? visitId=null)
    {
        // Every member of a business/relationship/service group shares the same tenant and consent
        // predicates. A correlated NOT EXISTS selects the latest with a deterministic tie breaker,
        // without grouping all historical records before a single-visit revalidation.
        var latest=scopedVisits.Where(v=>!db.Visits.Any(other=>other.BusinessId==v.BusinessId &&
            other.CustomerRelationshipId==v.CustomerRelationshipId && other.BusinessServiceId==v.BusinessServiceId &&
            (other.VisitedOn>v.VisitedOn || other.VisitedOn==v.VisitedOn &&
                ((other.VisitedAtUtc??other.CreatedUtc) > (v.VisitedAtUtc??v.CreatedUtc) ||
                (other.VisitedAtUtc??other.CreatedUtc) == (v.VisitedAtUtc??v.CreatedUtc) &&
                (other.CreatedUtc>v.CreatedUtc || other.CreatedUtc==v.CreatedUtc && other.Id.CompareTo(v.Id)>0)))));
        if(visitId is { } id)latest=latest.Where(v=>v.Id==id);
        if(afterDue is { } due)latest=latest.Where(v=>v.ProviderDue>due || v.ProviderDue==due && v.Id.CompareTo(afterId)>0);
        var rows = await (from v in latest
            join r in db.CustomerRelationships.AsNoTracking() on v.CustomerRelationshipId equals r.Id
            join service in db.BusinessServices.AsNoTracking() on v.BusinessServiceId equals service.Id
            where service.IsActive
            join p in db.ReminderPreferences.AsNoTracking() on r.Id equals p.CustomerRelationshipId into prefs
            from p in prefs.DefaultIfEmpty()
            orderby v.ProviderDue, v.Id
            select new
            {
                v.Id, v.BusinessId, v.CustomerRelationshipId, v.BusinessServiceId, v.ServiceName,
                v.VisitedOn, v.BaseDue, v.ProviderDue, v.RecurrenceUnit,v.RecurrenceCount,v.VisitedAtUtc,v.BaseDueAtUtc,v.ProviderDueAtUtc,
                Weekdays = p == null ? 0 : p.Weekdays,
                Enabled = p == null || p.Enabled,
                LeadDays = (p == null ? (int?)null : p.LeadDays) ?? db.PlatformSettings.Where(s=>s.Id==1).Select(s=>(int?)s.DefaultReminderLeadDays).SingleOrDefault(),
                Override = db.DueOverrides.AsNoTracking()
                    .Where(o => o.VisitId == v.Id && o.AccountId == r.CustomerAccountId)
                    .Select(o => o.OverrideDate).SingleOrDefault()
            }).Skip(skip).Take(take).ToListAsync(ct);
        return rows.Select(v =>
        {
            var suggested = RecurringDue.Suggest(v.ProviderDue, v.Weekdays);
            var effective = RecurringDue.Effective(v.VisitedOn, suggested, v.Override);
            DateTimeOffset? suggestedAt=null,effectiveAt=null;
            if(v.ProviderDueAtUtc is { } providerAt)
            {
                suggestedAt=ServiceRecurrence.MoveToDate(providerAt,suggested)??providerAt;
                suggested=ServiceRecurrence.Today(suggestedAt.Value);
                effective=RecurringDue.Effective(v.VisitedOn,suggested,v.Override);
                effectiveAt=ServiceRecurrence.MoveToDate(suggestedAt.Value,effective)??suggestedAt;
                effective=ServiceRecurrence.Today(effectiveAt.Value);
            }
            return new RecurringObligation(v.Id, v.BusinessId, v.CustomerRelationshipId, v.BusinessServiceId,
                v.ServiceName, v.VisitedOn, v.BaseDue, v.ProviderDue, suggested,
                effective, v.Enabled, v.LeadDays, v.Weekdays,
                v.Override is { } date && date > v.VisitedOn ? date : null,
                v.RecurrenceUnit,v.RecurrenceCount,v.VisitedAtUtc,v.BaseDueAtUtc,v.ProviderDueAtUtc,suggestedAt,effectiveAt);
        }).ToList();
    }
}
