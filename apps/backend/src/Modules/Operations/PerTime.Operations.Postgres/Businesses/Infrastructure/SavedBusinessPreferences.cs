using Microsoft.EntityFrameworkCore;
using PerTime.Operations;

namespace PerTime.Operations.Postgres;

/// <summary>Idempotent customer-only bookmark state, scoped to ongoing granted consent.</summary>
public sealed class SavedBusinessPreferences(OperationsDbContext db,BookingEngine locks,TimeProvider clock) : ISavedBusinessPreferences
{
    public async Task<bool> SetAsync(Guid account,Guid business,bool saved,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        await locks.LockAccount(account,ct);
        if(await locks.LockBusiness(business,ct) is null||await locks.LockRelationship(account,business,ct) is null)return false;
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO pertime.customer_saved_businesses ("AccountId","BusinessId","IsSaved","UpdatedUtc")
            VALUES ({account},{business},{saved},{clock.GetUtcNow()})
            ON CONFLICT ("AccountId","BusinessId") DO UPDATE SET "IsSaved"=EXCLUDED."IsSaved","UpdatedUtc"=EXCLUDED."UpdatedUtc"
            """,ct);
        await tx.CommitAsync(ct);return true;
    }
}
