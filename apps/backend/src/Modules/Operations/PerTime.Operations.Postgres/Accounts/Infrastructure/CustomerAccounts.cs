using PerTime.Operations;
using Microsoft.EntityFrameworkCore;

namespace PerTime.Operations.Postgres;

/// <summary>Registers a self-service account only after the caller has verified possession of the canonical mobile.
/// Re-registration preserves the existing global account and profile; it cannot grant privileged roles.</summary>
public sealed class CustomerAccounts(OperationsDbContext db, TimeProvider clock) : ICustomerAccounts
{
    public Task<Guid> RegisterVerifiedAsync(string canonicalMobile,string displayName,CancellationToken ct)=>
        RegisterRoleAsync(canonicalMobile,displayName,"customer",ct);
    public Task<Guid> RegisterProviderVerifiedAsync(string canonicalMobile,string displayName,CancellationToken ct)=>
        RegisterRoleAsync(canonicalMobile,displayName,"provider",ct);

    private async Task<Guid> RegisterRoleAsync(string canonicalMobile, string displayName,string role, CancellationToken ct)
    {
        var registration=Account.Register(Guid.NewGuid(),canonicalMobile,displayName,clock.GetUtcNow());

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO pertime.accounts ("Id","Mobile","DisplayName","CreatedUtc")
            VALUES ({registration.Id}, {registration.Mobile}, {registration.DisplayName}, {registration.CreatedUtc})
            ON CONFLICT ("Mobile") DO NOTHING
            """, ct);
        var accountId = await db.Accounts.AsNoTracking().Where(a => a.Mobile == canonicalMobile)
            .Select(a => a.Id).SingleAsync(ct);
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO pertime.account_roles ("AccountId","Role") VALUES ({accountId}, {role})
            ON CONFLICT ("AccountId","Role") DO NOTHING
            """, ct);
        await tx.CommitAsync(ct);
        return accountId;
    }
}
