using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PerTime.Operations;

namespace PerTime.Operations.Postgres;

/// <summary>Durable, in-app-only reminders. A stable unique source key makes concurrent
/// workers and retries safe. Delivery to an external SMS provider is not part of this service.</summary>
public sealed class InternalReminderGenerator(OperationsDbContext db, RecurringDueQueries dues, TenantScope tenant, TimeProvider clock) : IInternalReminderGenerator
{
    public async Task<int> GenerateAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var created = 0;
        const int pageSize = 100;
        DateOnly? afterDue=null;Guid afterId=default;
        for (;;)
        {
            ct.ThrowIfCancellationRequested();
            var candidates = await dues.ForWorker(afterDue, afterId, pageSize, ct);
            foreach (var candidate in candidates)
            {
                if (!RecurringReminderTiming.IsDue(candidate, now)) continue;
                created += await GenerateOneAsync(candidate, ct);
            }
            if (candidates.Count < pageSize) return created;
            afterDue=candidates[^1].ProviderDue;afterId=candidates[^1].VisitId;
        }
    }

    private async Task<int> GenerateOneAsync(RecurringObligation candidate, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // Share the relationship lock used by preference/override and future consent writes.
        var locked = await db.CustomerRelationships.FromSql($"""
            SELECT * FROM pertime.customer_relationships r WHERE r."Id" = {candidate.RelationshipId}
            AND r."ConsentState" = 'granted' AND r."ConsentedUtc" IS NOT NULL AND r."CustomerAccountId" IS NOT NULL
            FOR UPDATE
            """).AsNoTracking().ToListAsync(ct);
        var relation = locked.SingleOrDefault();
        if (relation?.CustomerAccountId is not { } account || !await tenant.CustomerRelationships(account)
            .AnyAsync(r => r.Id == relation.Id, ct)) return 0;

        // A fresh read inside the lock prevents a stale scheduled candidate from generating
        // notifications after changes to consent, lead days, preference or due override.
        var current = await dues.ForCustomerVisit(account,candidate.BusinessId,candidate.VisitId,ct);
        if (current is null || !RecurringReminderTiming.IsDue(current, clock.GetUtcNow())) return 0;
        var source = RecurringReminderTiming.SourceKey(current);
        var message = $"موعد مراجعه برای {current.ServiceName}: {current.EffectiveDue.ToString("yyyy/MM/dd", CultureInfo.GetCultureInfo("fa-IR"))}";
        if(current.EffectiveDueAtUtc is { } at)message += " "+ServiceRecurrence.LocalTime(at).ToString("HH:mm",CultureInfo.InvariantCulture);
        var count = await db.Database.ExecuteSqlAsync($"""
            INSERT INTO pertime.notifications ("Id","RecipientAccountId","BusinessId","SourceKey","Kind","Message","CreatedUtc","ReadUtc")
            VALUES ({Guid.NewGuid()},{account},{candidate.BusinessId},{source},'recurring_due',{message},{clock.GetUtcNow()},NULL)
            ON CONFLICT ("RecipientAccountId","SourceKey") DO NOTHING
            """, ct);
        await tx.CommitAsync(ct);
        return count;
    }
}
