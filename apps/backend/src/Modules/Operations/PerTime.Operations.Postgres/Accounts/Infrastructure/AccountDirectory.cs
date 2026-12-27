using Microsoft.EntityFrameworkCore;
using PerTime.Operations;

namespace PerTime.Operations.Postgres;

public sealed class AccountDirectory(OperationsDbContext db) : IAccountDirectory
{
    public async Task<AccountProfileView?> ProfileAsync(Guid account,CancellationToken ct)
    {
        var row=await db.Accounts.AsNoTracking().Where(a=>a.Id==account)
            .Select(a=>new {a.DisplayName,a.Mobile}).SingleOrDefaultAsync(ct);
        return row is null?null:new(row.DisplayName,"••••"+row.Mobile[^4..]);
    }

    public Task<Guid?> FindVerifiedMobileAsync(string canonicalMobile,CancellationToken ct) =>
        db.Accounts.AsNoTracking().Where(a=>a.Mobile==canonicalMobile).Select(a=>(Guid?)a.Id).SingleOrDefaultAsync(ct);
}
