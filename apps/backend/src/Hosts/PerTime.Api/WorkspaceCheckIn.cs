using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;

// Acceptance-only check-in. Never mapped by the PostgreSQL host or legacy workspace.
internal static class WorkspaceCheckIn
{
    private const string Prefix="pertime:v1:";
    private sealed record RedeemInput(string? Code);
    private sealed record ReceiptRow(string Id,int RelationshipId,string DisplayName);

    internal static async Task Initialize(WorkspaceDb db)
    {
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS LocalCheckIns(
                Id TEXT PRIMARY KEY,
                BusinessId INTEGER NOT NULL REFERENCES DemoBusinesses(Id),
                RelationshipId INTEGER NOT NULL REFERENCES LocalBusinessRelationships(Id),
                CustomerAccountId TEXT NOT NULL REFERENCES LocalAcceptanceAccounts(Id),
                TokenDigest TEXT NOT NULL UNIQUE CHECK(length(TokenDigest)=64),
                IssuedUnixMs INTEGER NOT NULL,
                ExpiresUnixMs INTEGER NOT NULL CHECK(ExpiresUnixMs=IssuedUnixMs+120000),
                RedeemedUnixMs INTEGER NULL,
                RedeemedByAccountId TEXT NULL REFERENCES LocalAcceptanceAccounts(Id),
                RevokedUnixMs INTEGER NULL,
                CHECK((RedeemedUnixMs IS NULL AND RedeemedByAccountId IS NULL) OR
                      (RedeemedUnixMs IS NOT NULL AND RedeemedByAccountId IS NOT NULL)),
                CHECK(RedeemedUnixMs IS NULL OR RevokedUnixMs IS NULL))
            """);
        await db.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS IX_LocalCheckIns_Relationship ON LocalCheckIns(BusinessId,RelationshipId,CustomerAccountId,ExpiresUnixMs)");
    }

    internal static void Map(RouteGroupBuilder api)
    {
        api.MapPost("/customer/businesses/{businessId:int}/check-in/issue",Issue)
            .RequireAuthorization(p=>p.RequireRole("customer"));
        api.MapPost("/provider/businesses/{businessId:int}/check-in/redeem",Redeem)
            .RequireAuthorization(p=>p.RequireRole("provider"));
    }

    private static async Task<IResult> Issue(int businessId,ClaimsPrincipal user,WorkspaceDb db,CancellationToken ct)
    {
        var actor=WorkspaceIdentity.Owner(user);
        var mobile=WorkspaceIdentity.Mobile(user);
        if(string.IsNullOrEmpty(actor)||string.IsNullOrEmpty(mobile)||WorkspaceIdentity.IsLegacy(user))
            return Results.NotFound();
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var relationshipId=await db.Database.SqlQuery<int>($"""
            SELECT r.Id AS Value FROM LocalBusinessRelationships r
            JOIN LocalGrantedClients g ON g.ClientId=r.ClientId
            JOIN DemoClientMobiles m ON m.ClientId=r.ClientId AND m.BusinessId=r.BusinessId AND m.Mobile=r.Mobile
            JOIN DemoClients c ON c.Id=r.ClientId AND c.BusinessId=r.BusinessId
            JOIN LocalAcceptanceAccounts a ON a.Id={actor} AND '0'||substr(a.Mobile,4)=r.Mobile
            WHERE r.BusinessId={businessId} AND r.Mobile={mobile} AND r.State='granted'
            """).SingleOrDefaultAsync(ct);
        if(relationshipId==0)return Results.NotFound();
        var now=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var expires=now+120000;
        // A newly issued code revokes the previous outstanding code for this relationship.
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE LocalCheckIns SET RevokedUnixMs={now}
            WHERE BusinessId={businessId} AND RelationshipId={relationshipId} AND CustomerAccountId={actor}
            AND RedeemedUnixMs IS NULL AND RevokedUnixMs IS NULL AND ExpiresUnixMs>{now}
            """,ct);
        var code=Prefix+Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+','-').Replace('/','_');
        var id=Guid.NewGuid().ToString();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO LocalCheckIns(Id,BusinessId,RelationshipId,CustomerAccountId,TokenDigest,IssuedUnixMs,ExpiresUnixMs)
            VALUES({id},{businessId},{relationshipId},{actor},{Digest(code)},{now},{expires})
            """,ct);
        await tx.CommitAsync(ct);
        return Results.Ok(new{code,expiresUtc=DateTimeOffset.FromUnixTimeMilliseconds(expires)});
    }

    private static async Task<IResult> Redeem(int businessId,RedeemInput input,ClaimsPrincipal user,WorkspaceDb db,CancellationToken ct)
    {
        var code=input.Code;
        if(!Valid(code))return Results.NotFound();
        var actor=WorkspaceIdentity.Owner(user);
        if(string.IsNullOrEmpty(actor)||WorkspaceConsent.IsLegacyProvider(user))
            return Results.NotFound();
        var digest=Digest(code!);
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var now=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        // Keep authorization, consent, expiry and one-time consumption in the same
        // SQLite write transaction. No customer data is returned before a successful update.
        var changed=await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE LocalCheckIns SET RedeemedUnixMs={now},RedeemedByAccountId={actor}
            WHERE TokenDigest={digest} AND BusinessId={businessId} AND RedeemedUnixMs IS NULL
            AND RevokedUnixMs IS NULL AND ExpiresUnixMs>{now}
            AND EXISTS(
                SELECT 1 FROM DemoBusinesses b
                JOIN LocalBusinessRelationships r ON r.BusinessId=b.Id
                JOIN LocalGrantedClients g ON g.ClientId=r.ClientId
                JOIN DemoClients c ON c.Id=r.ClientId AND c.BusinessId=b.Id
                JOIN DemoClientMobiles m ON m.ClientId=c.Id AND m.BusinessId=b.Id AND m.Mobile=r.Mobile
                JOIN LocalAcceptanceAccounts a ON a.Id=LocalCheckIns.CustomerAccountId AND '0'||substr(a.Mobile,4)=r.Mobile
                JOIN LocalAcceptanceAccounts owner ON owner.Id=b.Owner
                WHERE b.Id=LocalCheckIns.BusinessId AND b.Owner={actor}
                AND r.Id=LocalCheckIns.RelationshipId AND r.State='granted')
            """,ct);
        if(changed!=1)return Results.NotFound();
        var receipt=await db.Database.SqlQuery<ReceiptRow>($"""
            SELECT q.Id,q.RelationshipId,c.Name AS DisplayName
            FROM LocalCheckIns q JOIN LocalBusinessRelationships r ON r.Id=q.RelationshipId
            JOIN DemoClients c ON c.Id=r.ClientId AND c.BusinessId=q.BusinessId
            WHERE q.TokenDigest={digest} AND q.BusinessId={businessId}
            """).SingleAsync(ct);
        await tx.CommitAsync(ct);
        return Results.Ok(new{id=receipt.Id,customerRelationshipId=receipt.RelationshipId.ToString(System.Globalization.CultureInfo.InvariantCulture),
            receipt.DisplayName,redeemedUtc=DateTimeOffset.FromUnixTimeMilliseconds(now)});
    }

    private static bool Valid(string? code)=>code is not null&&code.Length==Prefix.Length+43
        &&code.StartsWith(Prefix,StringComparison.Ordinal)&&code[Prefix.Length..].All(c=>char.IsAsciiLetterOrDigit(c)||c is '-' or '_');
    private static string Digest(string code)=>Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(code)));
}
