using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PerTime.Operations;

namespace PerTime.Operations.Postgres;

/// <summary>Durable, in-app-only reminders. A stable unique source key makes concurrent
/// workers and retries safe. Delivery to an external SMS provider is not part of this service.</summary>
public sealed class InternalReminderGenerator(OperationsDbContext db, RecurringDueQueries dues, TenantScope tenant, TimeProvider clock)
{
    public async Task<int> GenerateAsync(CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), TimeZoneInfo.FindSystemTimeZoneById("Asia/Tehran")).DateTime);
        var created = 0;
        const int pageSize = 100;
        for (var skip = 0; ; skip += pageSize)
        {
            ct.ThrowIfCancellationRequested();
            var candidates = await dues.ForWorker(skip, pageSize, ct);
            foreach (var candidate in candidates)
            {
                if (!IsDue(candidate, today)) continue;
                created += await GenerateOneAsync(candidate, today, ct);
            }
            if (candidates.Count < pageSize) return created;
        }
    }

    private static bool IsDue(RecurringObligation due, DateOnly today) =>
        due.RemindersEnabled && due.LeadDays is { } lead && due.EffectiveDue >= today &&
        due.EffectiveDue.DayNumber - today.DayNumber <= lead;

    private async Task<int> GenerateOneAsync(RecurringObligation candidate, DateOnly today, CancellationToken ct)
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
        RecurringObligation? current = null;
        for (var skip = 0; ; skip += 100)
        {
            var page = await dues.ForCustomer(account, candidate.BusinessId, skip, 100, ct);
            current = page.FirstOrDefault(r => r.VisitId == candidate.VisitId);
            if (current is not null || page.Count < 100) break;
        }
        if (current is null || !IsDue(current, today)) return 0;
        var source = "recurring:" + current.VisitId.ToString("N") + ":" + current.EffectiveDue.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var message = $"موعد مراجعه برای {current.ServiceName}: {current.EffectiveDue.ToString("yyyy/MM/dd", CultureInfo.GetCultureInfo("fa-IR"))}";
        var count = await db.Database.ExecuteSqlAsync($"""
            INSERT INTO pertime.notifications ("Id","RecipientAccountId","BusinessId","SourceKey","Kind","Message","CreatedUtc","ReadUtc")
            VALUES ({Guid.NewGuid()},{account},{candidate.BusinessId},{source},'recurring_due',{message},{clock.GetUtcNow()},NULL)
            ON CONFLICT ("RecipientAccountId","SourceKey") DO NOTHING
            """, ct);
        await tx.CommitAsync(ct);
        return count;
    }
}
