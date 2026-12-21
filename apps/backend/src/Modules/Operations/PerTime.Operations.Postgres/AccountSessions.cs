using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;

namespace PerTime.Operations.Postgres;

public sealed record SessionIdentity(Guid SessionId,Guid AccountId,string Role,DateTimeOffset ExpiresUtc);
public sealed class IssuedSession
{
    public required SessionIdentity Identity { get; init; }
    [System.Text.Json.Serialization.JsonIgnore]
    public required string Token { get; init; }
}
/// <summary>Opaque, high-entropy server-side sessions. Only a token digest is persisted.
/// Callers supply the approved absolute lifetime; session issuance never creates or grants roles.</summary>
public sealed class AccountSessions(OperationsDbContext db,TimeProvider clock)
{
    public async Task<IssuedSession?> IssueAsync(Guid accountId,string role,TimeSpan lifetime,CancellationToken ct)
    {
        if(lifetime<=TimeSpan.Zero)throw new ArgumentOutOfRangeException(nameof(lifetime));
        if(!await db.AccountRoles.AnyAsync(x=>x.AccountId==accountId&&x.Role==role,ct))return null;
        var now=clock.GetUtcNow();
        var token=Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+','-').Replace('/','_');
        var row=new AccountSession{Id=Guid.NewGuid(),AccountId=accountId,Role=role,IssuedUtc=now,ExpiresUtc=now+lifetime,TokenDigest=Digest(token)};
        db.AccountSessions.Add(row);await db.SaveChangesAsync(ct);
        return new IssuedSession{Identity=new(row.Id,row.AccountId,row.Role,row.ExpiresUtc),Token=token};
    }
    public async Task<SessionIdentity?> ValidateAsync(string? token,CancellationToken ct)
    {
        if(!ValidToken(token))return null;
        var digest=Digest(token!);var now=clock.GetUtcNow();
        return await db.AccountSessions.AsNoTracking().Where(s=>s.TokenDigest==digest&&s.RevokedUtc==null&&s.ExpiresUtc>now&&db.AccountRoles.Any(r=>r.AccountId==s.AccountId&&r.Role==s.Role))
            .Select(s=>new SessionIdentity(s.Id,s.AccountId,s.Role,s.ExpiresUtc)).SingleOrDefaultAsync(ct);
    }
    public async Task RevokeAsync(string? token,CancellationToken ct)
    {
        if(!ValidToken(token))return;
        var digest=Digest(token!);var now=clock.GetUtcNow();
        await db.AccountSessions.Where(s=>s.TokenDigest==digest&&s.RevokedUtc==null).ExecuteUpdateAsync(set=>set.SetProperty(s=>s.RevokedUtc,now),ct);
    }
    public async Task<bool> RevokeForRoleAsync(string? token,string role,CancellationToken ct)
    {
        if(!ValidToken(token))return false;
        var digest=Digest(token!);var now=clock.GetUtcNow();
        return await db.AccountSessions.Where(s=>s.TokenDigest==digest&&s.Role==role&&s.RevokedUtc==null)
            .ExecuteUpdateAsync(set=>set.SetProperty(s=>s.RevokedUtc,now),ct)>0;
    }
    private static bool ValidToken(string? token)=>token is {Length:43}&&token.All(c=>char.IsAsciiLetterOrDigit(c)||c is '-' or '_');
    private static string Digest(string token)=>Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(token)));
}
