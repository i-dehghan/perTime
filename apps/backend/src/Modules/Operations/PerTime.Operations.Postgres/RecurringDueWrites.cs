using Microsoft.EntityFrameworkCore;
using PerTime.Operations;

namespace PerTime.Operations.Postgres;

public sealed record DuePreferences(int Weekdays, bool Enabled, int? LeadDays, bool SmsEnabled=false);
public enum DueWriteResult { Saved, NotFound, Invalid }

public sealed class RecurringDueWrites(OperationsDbContext db, TenantScope tenant, TimeProvider clock)
{
    public async Task<DuePreferences?> PreferencesAsync(Guid account, Guid business, CancellationToken ct)
    {
        var relationship = await tenant.CustomerRelationships(account).Where(r => r.BusinessId == business)
            .Select(r => (Guid?)r.Id).SingleOrDefaultAsync(ct);
        if (relationship is null) return null;
        var stored=await db.ReminderPreferences.AsNoTracking().Where(p => p.CustomerRelationshipId == relationship)
            .Select(p => new DuePreferences(p.Weekdays, p.Enabled, p.LeadDays,p.SmsEnabled)).SingleOrDefaultAsync(ct);
        var lead=stored?.LeadDays??await db.PlatformSettings.AsNoTracking().Where(s=>s.Id==1).Select(s=>(int?)s.DefaultReminderLeadDays).SingleOrDefaultAsync(ct);
        return stored is null?new DuePreferences(0,true,lead):stored with {LeadDays=lead};
    }

    private async Task<CustomerRelationship?> LockGrantedAsync(Guid account, Guid business, CancellationToken ct)
    {
        // The row lock serializes with consent transitions. Recheck account/role/mobile in the
        // actual write transaction, not just during an earlier endpoint-level permission check.
        var rows = await db.CustomerRelationships.FromSql($"""
            SELECT * FROM pertime.customer_relationships r
            WHERE r."BusinessId" = {business} AND r."CustomerAccountId" = {account}
              AND r."ConsentState" = 'granted' AND r."ConsentedUtc" IS NOT NULL
              AND EXISTS (SELECT 1 FROM pertime.accounts a WHERE a."Id" = {account} AND a."Mobile" = r."Mobile")
              AND EXISTS (SELECT 1 FROM pertime.account_roles a WHERE a."AccountId" = {account} AND a."Role" = 'customer')
            FOR UPDATE
            """).ToListAsync(ct);
        return rows.SingleOrDefault();
    }

    public async Task<DueWriteResult> SavePreferencesAsync(Guid account, Guid business, int weekdays, bool enabled, int leadDays, CancellationToken ct,bool? smsEnabled=null)
    {
        if (weekdays is < 0 or > 127 || leadDays is < 1 or > 30) return DueWriteResult.Invalid;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var relation = await LockGrantedAsync(account, business, ct);
        if (relation is null) return DueWriteResult.NotFound;
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO pertime.reminder_preferences ("CustomerRelationshipId","Weekdays","Enabled","LeadDays","SmsEnabled")
            VALUES ({relation.Id},{weekdays},{enabled},{leadDays},{enabled&&smsEnabled==true})
            ON CONFLICT ("CustomerRelationshipId") DO UPDATE SET "Weekdays"=EXCLUDED."Weekdays",
                "Enabled"=EXCLUDED."Enabled","LeadDays"=EXCLUDED."LeadDays",
                "SmsEnabled"=CASE WHEN NOT EXCLUDED."Enabled" THEN FALSE ELSE COALESCE({smsEnabled},reminder_preferences."SmsEnabled") END
            """, ct);
        await tx.CommitAsync(ct);
        return DueWriteResult.Saved;
    }

    // Independent mute control preserves previous custom days and lead interval.
    // Without an explicit preference, nullable lead continues using the platform default.
    // Re-enabling reminders does not re-enable external SMS consent.
    public async Task<DueWriteResult> SetReminderEnabledAsync(Guid account,Guid business,bool enabled,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var relation=await LockGrantedAsync(account,business,ct);
        if(relation is null)return DueWriteResult.NotFound;
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO pertime.reminder_preferences ("CustomerRelationshipId","Weekdays","Enabled","LeadDays","SmsEnabled")
            VALUES ({relation.Id},0,{enabled},NULL,FALSE)
            ON CONFLICT ("CustomerRelationshipId") DO UPDATE SET "Enabled"=EXCLUDED."Enabled",
                "SmsEnabled"=CASE WHEN NOT EXCLUDED."Enabled" THEN FALSE ELSE reminder_preferences."SmsEnabled" END
            """,ct);
        await tx.CommitAsync(ct);return DueWriteResult.Saved;
    }

    public async Task<DueWriteResult> SaveOverrideAsync(Guid account, Guid business, Guid visit, DateOnly? date, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var relation = await LockGrantedAsync(account, business, ct);
        if (relation is null) return DueWriteResult.NotFound;
        var current = await db.Visits.AsNoTracking().Where(v => v.Id == visit && v.BusinessId == business &&
            v.CustomerRelationshipId == relation.Id)
            .Select(v => new {v.Id,v.VisitedOn}).SingleOrDefaultAsync(ct);
        if (current is null) return DueWriteResult.NotFound;
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), TimeZoneInfo.FindSystemTimeZoneById("Asia/Tehran")).DateTime);
        if (date is { } chosen && (chosen < today || chosen <= current.VisitedOn || chosen.Year > 2100)) return DueWriteResult.Invalid;
        // A null override resets the effective date without deleting any previous visit or preference.
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO pertime.visit_due_overrides ("VisitId","AccountId","OverrideDate","UpdatedUtc")
            VALUES ({visit},{account},{date},{clock.GetUtcNow()})
            ON CONFLICT ("VisitId","AccountId") DO UPDATE SET "OverrideDate"=EXCLUDED."OverrideDate","UpdatedUtc"=EXCLUDED."UpdatedUtc"
            """, ct);
        await tx.CommitAsync(ct);
        return DueWriteResult.Saved;
    }
}
