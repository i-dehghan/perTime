using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PerTime.Operations;

namespace PerTime.Operations.Postgres;

public sealed record SmsTariffView(string AmountRial, DateTimeOffset CreatedUtc);

/// <summary>Prices are administrator-managed, append-only and never seeded. Claims
/// snapshot a revision; revisions must not alter existing holds or ledger entries.</summary>
public sealed class SmsTariffs(OperationsDbContext db,TimeProvider clock)
{
    public async Task<SmsTariffView?> CurrentAsync(CancellationToken ct)
    {
        var row=await db.SmsTariffRevisions.AsNoTracking().OrderByDescending(t=>t.Id).FirstOrDefaultAsync(ct);
        return row is null?null:View(row);
    }

    public async Task<SmsTariffView?> SaveAsync(Guid actor,string? amount,CancellationToken ct)
    {
        if(amount is null||!long.TryParse(amount,NumberStyles.None,CultureInfo.InvariantCulture,out var value)||value<=0||
            !await db.AccountRoles.AnyAsync(r=>r.AccountId==actor&&r.Role=="admin",ct))return null;
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        // Serialize the platform-wide revision stream, including its initial insert.
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(182736, 1)",ct);
        var existing=await db.SmsTariffRevisions.AsNoTracking().OrderByDescending(t=>t.Id).FirstOrDefaultAsync(ct);
        if(existing?.AmountRial==value)return View(existing);
        var row=new SmsTariffRevision{AmountRial=value,UpdatedByAccountId=actor,CreatedUtc=clock.GetUtcNow()};
        db.SmsTariffRevisions.Add(row);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
        return View(row);
    }
    private static SmsTariffView View(SmsTariffRevision row)=>new(row.AmountRial.ToString(CultureInfo.InvariantCulture),row.CreatedUtc);
}
