using Microsoft.EntityFrameworkCore;
using PerTime.Operations;

namespace PerTime.Operations.Postgres;

public sealed record RecurringObligation(Guid VisitId, Guid BusinessId, Guid RelationshipId,
    Guid ServiceId, string ServiceName, DateOnly VisitedOn, DateOnly BaseDue, DateOnly ProviderDue,
    DateOnly SuggestedDue, DateOnly EffectiveDue, bool RemindersEnabled, int? LeadDays, int Weekdays,
    DateOnly? CustomerOverride);

public sealed class RecurringDueQueries(OperationsDbContext db, TenantScope tenant)
{
    public Task<List<RecurringObligation>> ForCustomer(Guid accountId, int skip, int take, CancellationToken ct) =>
        Read(tenant.CustomerVisits(accountId), skip, take, ct);

    public Task<List<RecurringObligation>> ForCustomer(Guid accountId, Guid businessId, int skip, int take, CancellationToken ct) =>
        Read(tenant.CustomerVisits(accountId, businessId), skip, take, ct);

    public Task<List<RecurringObligation>> ForProvider(Guid accountId, Guid businessId, int skip, int take, CancellationToken ct) =>
        Read(tenant.ProviderVisits(accountId, businessId), skip, take, ct);

    internal Task<List<RecurringObligation>> ForWorker(int skip, int take, CancellationToken ct) =>
        Read(tenant.ReminderVisits(), skip, take, ct);

    private async Task<List<RecurringObligation>> Read(IQueryable<ServiceVisit> scopedVisits, int skip, int take, CancellationToken ct)
    {
        // Pick the latest recorded visit per relationship/service using a deterministic tie breaker.
        // Obsolete history is retained; it does not produce additional active recurring obligations.
        var latestIds = scopedVisits.GroupBy(v => new { v.CustomerRelationshipId, v.BusinessServiceId })
            .Select(g => g.OrderByDescending(v => v.VisitedOn).ThenByDescending(v => v.CreatedUtc).ThenByDescending(v => v.Id)
                .Select(v => v.Id).First());
        var rows = await (from v in scopedVisits
            where latestIds.Contains(v.Id)
            join r in db.CustomerRelationships.AsNoTracking() on v.CustomerRelationshipId equals r.Id
            join service in db.BusinessServices.AsNoTracking() on v.BusinessServiceId equals service.Id
            where service.IsActive
            join p in db.ReminderPreferences.AsNoTracking() on r.Id equals p.CustomerRelationshipId into prefs
            from p in prefs.DefaultIfEmpty()
            orderby v.ProviderDue, v.Id
            select new
            {
                v.Id, v.BusinessId, v.CustomerRelationshipId, v.BusinessServiceId, v.ServiceName,
                v.VisitedOn, v.BaseDue, v.ProviderDue,
                Weekdays = p == null ? 0 : p.Weekdays,
                Enabled = p == null || p.Enabled,
                LeadDays = p == null ? db.PlatformSettings.Where(s=>s.Id==1).Select(s=>(int?)s.DefaultReminderLeadDays).SingleOrDefault() : p.LeadDays,
                Override = db.DueOverrides.AsNoTracking()
                    .Where(o => o.VisitId == v.Id && o.AccountId == r.CustomerAccountId)
                    .Select(o => o.OverrideDate).SingleOrDefault()
            }).Skip(skip).Take(take).ToListAsync(ct);
        return rows.Select(v =>
        {
            var suggested = RecurringDue.Suggest(v.ProviderDue, v.Weekdays);
            return new RecurringObligation(v.Id, v.BusinessId, v.CustomerRelationshipId, v.BusinessServiceId,
                v.ServiceName, v.VisitedOn, v.BaseDue, v.ProviderDue, suggested,
                RecurringDue.Effective(v.VisitedOn, suggested, v.Override), v.Enabled, v.LeadDays, v.Weekdays,
                v.Override is { } date && date > v.VisitedOn ? date : null);
        }).ToList();
    }
}
