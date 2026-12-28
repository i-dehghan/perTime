using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using PerTime.Operations;
using PerTime.Api;

// Local acceptance only. Membership invitation tokens are distinct from check-in.
internal static class WorkspaceMembershipInvitations
{
    private sealed record QrInput(string? Code);
    private sealed record Candidate(string Id,int BusinessId,string ProviderAccountId);
    private sealed record Relationship(int Id,string State);

    internal static async Task Initialize(WorkspaceDb db)
    {
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS LocalMembershipInvitations(
                Id TEXT PRIMARY KEY,
                BusinessId INTEGER NOT NULL REFERENCES DemoBusinesses(Id),
                ProviderAccountId TEXT NOT NULL REFERENCES LocalAcceptanceAccounts(Id),
                TokenDigest TEXT NOT NULL UNIQUE CHECK(length(TokenDigest)=64),
                IssuedUnixMs INTEGER NOT NULL,
                ExpiresUnixMs INTEGER NOT NULL CHECK(ExpiresUnixMs=IssuedUnixMs+120000),
                RedeemedUnixMs INTEGER NULL,
                RedeemedByAccountId TEXT NULL REFERENCES LocalAcceptanceAccounts(Id),
                RedeemedRelationshipId INTEGER NULL REFERENCES LocalBusinessRelationships(Id),
                RevokedUnixMs INTEGER NULL,
                CHECK((RedeemedUnixMs IS NULL)=(RedeemedByAccountId IS NULL) AND
                      (RedeemedUnixMs IS NULL)=(RedeemedRelationshipId IS NULL) AND
                      (RedeemedUnixMs IS NULL OR (RevokedUnixMs IS NULL AND RedeemedUnixMs>=IssuedUnixMs AND RedeemedUnixMs<ExpiresUnixMs))),
                CHECK(RevokedUnixMs IS NULL OR RevokedUnixMs>=IssuedUnixMs))
            """);
        await db.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS IX_LocalMembershipInvitations_Business ON LocalMembershipInvitations(BusinessId,ExpiresUnixMs)");
    }

    internal static void Map(RouteGroupBuilder api)
    {
        api.MapPost("/businesses/{businessId:int}/relationships/qr/issue",Issue).RequireAuthorization(p=>p.RequireRole("provider"));
        api.MapPost("/customer/relationships/qr/redeem",Redeem).RequireAuthorization(p=>p.RequireRole("customer"));
    }

    private static async Task<IResult> Issue(int businessId,ClaimsPrincipal user,WorkspaceDb db,CancellationToken ct)
    {
        var provider=WorkspaceIdentity.Owner(user);
        if(string.IsNullOrEmpty(provider)||WorkspaceConsent.IsLegacyProvider(user))return Results.NotFound();
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        if(!await db.Database.SqlQuery<int>($"""
            SELECT b.Id AS Value FROM DemoBusinesses b JOIN LocalAcceptanceAccounts a ON a.Id=b.Owner
            JOIN LocalVerifiedProviders verified ON verified.AccountId=a.Id
            WHERE b.Id={businessId} AND a.Id={provider}
            """).AnyAsync(ct))return Results.NotFound();
        var now=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();var expires=now+120000;
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE LocalMembershipInvitations SET RevokedUnixMs={now} WHERE BusinessId={businessId}
            AND RedeemedUnixMs IS NULL AND RevokedUnixMs IS NULL AND ExpiresUnixMs>{now}
            """,ct);
        var code=MembershipInviteCode.Create();var id=Guid.NewGuid().ToString();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO LocalMembershipInvitations (Id,BusinessId,ProviderAccountId,TokenDigest,IssuedUnixMs,ExpiresUnixMs)
            VALUES ({id},{businessId},{provider},{MembershipInviteCode.Digest(code)},{now},{expires})
            """,ct);
        await tx.CommitAsync(ct);return Results.Ok(new{code,expiresUtc=DateTimeOffset.FromUnixTimeMilliseconds(expires)});
    }

    private static async Task<IResult> Redeem(QrInput input,ClaimsPrincipal user,WorkspaceDb db,BookingRealtimeBus realtime,CancellationToken ct)
    {
        if(!MembershipInviteCode.Valid(input.Code)||WorkspaceIdentity.IsLegacy(user))return Results.NotFound();
        var actor=WorkspaceIdentity.Owner(user);var mobile=WorkspaceIdentity.Mobile(user);
        if(string.IsNullOrEmpty(actor)||string.IsNullOrEmpty(mobile))return Results.NotFound();
        var hash=MembershipInviteCode.Digest(input.Code!);
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var now=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var candidate=await db.Database.SqlQuery<Candidate>($"""
            SELECT q.Id,q.BusinessId,q.ProviderAccountId FROM LocalMembershipInvitations q
            JOIN DemoBusinesses b ON b.Id=q.BusinessId AND b.Owner=q.ProviderAccountId
            JOIN LocalAcceptanceAccounts owner ON owner.Id=b.Owner
            JOIN LocalVerifiedProviders verified ON verified.AccountId=owner.Id
            JOIN LocalAcceptanceAccounts customer ON customer.Id={actor} AND '0'||substr(customer.Mobile,4)={mobile}
            WHERE q.TokenDigest={hash} AND q.RevokedUnixMs IS NULL AND q.RedeemedUnixMs IS NULL AND q.ExpiresUnixMs>{now}
            """).SingleOrDefaultAsync(ct);
        if(candidate is null)return Results.NotFound();
        var existing=await db.Database.SqlQuery<Relationship>($"""
            SELECT Id,State FROM LocalBusinessRelationships WHERE BusinessId={candidate.BusinessId} AND Mobile={mobile}
            """).SingleOrDefaultAsync(ct);
        if(existing is not null&&existing.State!="pending")return Results.Conflict();
        var created=existing is null;
        int relationshipId;
        if(existing is null)
        {
            var requested=DateTimeOffset.FromUnixTimeMilliseconds(now).UtcDateTime.ToString("O",CultureInfo.InvariantCulture);
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO LocalBusinessRelationships (BusinessId,Mobile,State,RequestedUtc)
                VALUES ({candidate.BusinessId},{mobile},'pending',{requested})
                """,ct);
            relationshipId=await db.Database.SqlQueryRaw<int>("SELECT last_insert_rowid() AS Value").SingleAsync(ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO LocalMembershipEvents(RelationshipId,Actor,Direction,State,CreatedUtc) VALUES({relationshipId},{actor},'provider','pending',{requested})",ct);
        }
        else relationshipId=existing.Id;
        await WorkspaceNotifications.RecordMembershipInvite(db,candidate.BusinessId,mobile,ct);
        now=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var changed=await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE LocalMembershipInvitations SET RedeemedUnixMs={now},RedeemedByAccountId={actor},RedeemedRelationshipId={relationshipId}
            WHERE Id={candidate.Id} AND TokenDigest={hash} AND RedeemedUnixMs IS NULL AND RevokedUnixMs IS NULL AND ExpiresUnixMs>{now}
            """,ct);
        if(changed!=1)return Results.NotFound();
        await tx.CommitAsync(ct);if(created)realtime.PublishMembership(actor,candidate.ProviderAccountId);return Results.Ok(new{id=relationshipId.ToString(CultureInfo.InvariantCulture)});
    }
}
