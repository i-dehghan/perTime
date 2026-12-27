using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using PerTime.Operations;

namespace PerTime.Operations.Postgres;

public sealed record CheckInGrant(string Code, DateTimeOffset ExpiresUtc);
public sealed record CheckInReceipt(Guid Id, Guid CustomerRelationshipId, string DisplayName, DateTimeOffset RedeemedUtc);

public sealed class CheckInTokens(OperationsDbContext db,TenantScope tenant,TimeProvider clock)
{
    private const string Prefix="pertime:v1:";

    public async Task<CheckInGrant?> IssueAsync(Guid customer,Guid business,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var eligible=await tenant.CustomerRelationships(customer).Where(r=>r.BusinessId==business).Select(r=>(Guid?)r.Id).SingleOrDefaultAsync(ct);
        if(eligible is null)return null;
        if(!await LockRelationship(eligible.Value,ct)||!await tenant.CustomerRelationships(customer).AnyAsync(r=>r.Id==eligible.Value&&r.BusinessId==business,ct))return null;
        var now=clock.GetUtcNow();var expiry=now.AddMinutes(2);
        // Renewing the QR invalidates any previous unredeemed code, keeping complete audit history.
        await db.CustomerCheckIns.Where(r=>r.BusinessId==business&&r.CustomerRelationshipId==eligible.Value&&
            r.CustomerAccountId==customer&&r.RedeemedUtc==null&&r.RevokedUtc==null&&r.ExpiresUtc>now)
            .ExecuteUpdateAsync(set=>set.SetProperty(r=>r.RevokedUtc,now),ct);
        var code=Prefix+Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+','-').Replace('/','_');
        db.CustomerCheckIns.Add(new CustomerCheckIn{Id=Guid.NewGuid(),BusinessId=business,CustomerRelationshipId=eligible.Value,CustomerAccountId=customer,
            TokenDigest=Digest(code),IssuedUtc=now,ExpiresUtc=expiry});
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new(code,expiry);
    }

    public async Task<CheckInReceipt?> RedeemAsync(Guid provider,Guid business,string? code,CancellationToken ct)
    {
        if(code is null||!code.StartsWith(Prefix,StringComparison.Ordinal)||code.Length!=Prefix.Length+43||
            !code.AsSpan(Prefix.Length).ToString().All(c=>char.IsAsciiLetterOrDigit(c)||c is '-' or '_'))return null;
        if(!await tenant.OwnedBusinesses(provider).AnyAsync(b=>b.Id==business,ct))return null;
        var hash=Digest(code);var now=clock.GetUtcNow();
        var candidate=await db.CustomerCheckIns.AsNoTracking().Where(r=>r.BusinessId==business&&r.TokenDigest==hash&&r.RevokedUtc==null&&r.RedeemedUtc==null&&r.ExpiresUtc>now)
            .Select(r=>new{r.Id,r.CustomerRelationshipId,r.CustomerAccountId}).SingleOrDefaultAsync(ct);
        if(candidate is null)return null;
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        if(!await LockRelationship(candidate.CustomerRelationshipId,ct))return null;
        var relation=await tenant.ProviderCustomers(provider,business).Where(r=>r.Id==candidate.CustomerRelationshipId&&r.CustomerAccountId==candidate.CustomerAccountId)
            .Select(r=>new{r.Id,r.DisplayName}).SingleOrDefaultAsync(ct);
        if(relation is null)return null;
        now=clock.GetUtcNow();
        var updated=await db.CustomerCheckIns.Where(r=>r.Id==candidate.Id&&r.BusinessId==business&&r.TokenDigest==hash&&r.RevokedUtc==null&&r.RedeemedUtc==null&&r.ExpiresUtc>now)
            .ExecuteUpdateAsync(set=>set.SetProperty(r=>r.RedeemedUtc,now).SetProperty(r=>r.RedeemedByAccountId,provider),ct);
        if(updated!=1)return null;
        await tx.CommitAsync(ct);
        return new(candidate.Id,relation.Id,relation.DisplayName,now);
    }

    private async Task<bool> LockRelationship(Guid id,CancellationToken ct)=>
        (await db.CustomerRelationships.FromSql($"SELECT * FROM pertime.customer_relationships WHERE \"Id\"={id} FOR UPDATE").AsNoTracking().ToListAsync(ct)).Count==1;
    private static string Digest(string code)=>Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(code)));
}
