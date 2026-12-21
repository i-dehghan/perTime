using Microsoft.EntityFrameworkCore;
using PerTime.Operations;

namespace PerTime.Operations.Postgres;

public enum InitialAdminOutcome { Created, AlreadyProvisioned, NotVerifiedAccount, Conflict }

/// <summary>One-time operator-only bootstrap of an existing globally registered account.
/// No public API, account creation, OTP bypass, or later administrator grants.</summary>
public sealed class InitialAdminProvisioner(OperationsDbContext db,TimeProvider clock)
{
    public async Task<InitialAdminOutcome> BootstrapAsync(string canonicalMobile,CancellationToken ct)
    {
        if(canonicalMobile.Length!=13||!canonicalMobile.StartsWith("+989",StringComparison.Ordinal)||
           !canonicalMobile[1..].All(char.IsAsciiDigit))return InitialAdminOutcome.NotVerifiedAccount;
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        // Serialize the initial provisioning operation across processes in this database.
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(706377241836001)",ct);
        var account=await db.Accounts.AsNoTracking().SingleOrDefaultAsync(a=>a.Mobile==canonicalMobile,ct);
        if(account is null||!await db.AccountRoles.AnyAsync(r=>r.AccountId==account.Id&&(r.Role=="customer"||r.Role=="provider"),ct))
            return InitialAdminOutcome.NotVerifiedAccount;
        var audit=await db.InitialAdminAudits.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==1,ct);
        if(audit!=null)
            return audit.AccountId==account.Id&&await db.AccountRoles.AnyAsync(r=>r.AccountId==account.Id&&r.Role=="admin",ct)
                ?InitialAdminOutcome.AlreadyProvisioned:InitialAdminOutcome.Conflict;
        // Never bootstrap over an existing manually provisioned administrator.
        if(await db.AccountRoles.AnyAsync(r=>r.Role=="admin",ct))return InitialAdminOutcome.Conflict;
        db.AccountRoles.Add(new AccountRole{AccountId=account.Id,Role="admin"});
        db.InitialAdminAudits.Add(new InitialAdminAudit{Id=1,AccountId=account.Id,CreatedUtc=clock.GetUtcNow()});
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return InitialAdminOutcome.Created;
    }
}
