using Microsoft.EntityFrameworkCore;
using PerTime.Operations;

namespace PerTime.Operations.Postgres;

public sealed class PlatformReminderSettings(OperationsDbContext db) : IPlatformReminderSettings
{
    private Task<bool> IsAdmin(Guid actor,CancellationToken ct)=>db.AccountRoles.AnyAsync(r=>r.AccountId==actor&&r.Role=="admin",ct);
    public Task<int?> DefaultLeadDaysAsync(CancellationToken ct)=>db.PlatformSettings.AsNoTracking().Where(s=>s.Id==1).Select(s=>(int?)s.DefaultReminderLeadDays).SingleOrDefaultAsync(ct);
    public async Task<SettingsOutcome> SaveAsync(Guid admin,PlatformSettings? settings,CancellationToken ct)
    {
        if(!await IsAdmin(admin,ct))return SettingsOutcome.NotFound;
        if(settings is null||settings.UpdatedByAccountId!=admin||settings.Id!=1||settings.DefaultReminderLeadDays is <1 or >30)return SettingsOutcome.Invalid;
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO pertime.platform_settings ("Id","DefaultReminderLeadDays","UpdatedByAccountId","UpdatedUtc")
            VALUES ({settings.Id},{settings.DefaultReminderLeadDays},{settings.UpdatedByAccountId},{settings.UpdatedUtc})
            ON CONFLICT ("Id") DO UPDATE SET "DefaultReminderLeadDays"=EXCLUDED."DefaultReminderLeadDays",
                "UpdatedByAccountId"=EXCLUDED."UpdatedByAccountId","UpdatedUtc"=EXCLUDED."UpdatedUtc"
            """,ct);
        return SettingsOutcome.Saved;
    }
}
