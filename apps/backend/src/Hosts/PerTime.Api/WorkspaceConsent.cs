using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using PerTime.Identity;

// Local acceptance membership. The production consent store and routes remain unchanged.
internal static class WorkspaceConsent
{
    private sealed record InviteInput(string? Mobile);
    private sealed record DecisionInput(string? State);
    private sealed record CustomerRequest(string RelationshipId,string BusinessId,string BusinessName,string State,string RequestedUtc);
    private sealed record ProviderRequest(string Id,string State,string MobileHint,string RequestedUtc);
    private sealed record Relationship(int Id,int BusinessId,string Mobile,string State,int? ClientId);
    internal static bool IsLegacyProvider(ClaimsPrincipal user)=>WorkspaceIdentity.Owner(user)=="provider-demo";
    private static string Now()=>DateTime.UtcNow.ToString("O",CultureInfo.InvariantCulture);
    private static Task<bool> Owns(WorkspaceDb db,int id,ClaimsPrincipal user,CancellationToken ct)=>db.Database.SqlQuery<int>($"SELECT Id AS Value FROM DemoBusinesses WHERE Id={id} AND Owner={WorkspaceIdentity.Owner(user)}").AnyAsync(ct);
    public static async Task Initialize(WorkspaceDb db)
    {
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS LocalBusinessRelationships(Id INTEGER PRIMARY KEY AUTOINCREMENT, BusinessId INTEGER NOT NULL REFERENCES DemoBusinesses(Id), Mobile TEXT NOT NULL, State TEXT NOT NULL CHECK(State IN ('pending','granted','rejected','revoked')), ClientId INTEGER NULL REFERENCES DemoClients(Id), RequestedUtc TEXT NOT NULL, DecidedUtc TEXT NULL, UNIQUE(BusinessId,Mobile))");
        var now=Now();
        // Backfill the already consented synthetic seed once; never overwrite explicit decisions.
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO LocalBusinessRelationships(BusinessId,Mobile,State,ClientId,RequestedUtc,DecidedUtc) SELECT m.BusinessId,m.Mobile,'granted',m.ClientId,{now},{now} FROM LocalGrantedClients g JOIN DemoClientMobiles m ON m.ClientId=g.ClientId WHERE 1=1 ON CONFLICT(BusinessId,Mobile) DO NOTHING");
    }
    public static void Map(RouteGroupBuilder api)
    {
        api.MapGet("/businesses/{id:int}/relationships",async Task<IResult> (int id,ClaimsPrincipal user,WorkspaceDb db,CancellationToken ct)=>{
            if(!await Owns(db,id,user,ct)) return Results.NotFound();
            return Results.Ok(await db.Database.SqlQuery<ProviderRequest>($"SELECT CAST(Id AS TEXT) AS Id, State, '••••'||substr(Mobile,-4) AS MobileHint, RequestedUtc FROM LocalBusinessRelationships WHERE BusinessId={id} ORDER BY Id DESC").ToListAsync(ct));
        }).RequireAuthorization(p=>p.RequireRole("provider"));
        api.MapPost("/businesses/{id:int}/relationships",async Task<IResult> (int id,InviteInput input,ClaimsPrincipal user,WorkspaceDb db,CancellationToken ct)=>{
            if(!await Owns(db,id,user,ct)) return Results.NotFound();
            if(!IranianMobileNumber.TryParse(input.Mobile,out var mobile)) return Results.BadRequest();
            var national="0"+mobile.CanonicalValue[3..];
            await using var tx=await db.Database.BeginTransactionAsync(ct);
            var existing=await db.Database.SqlQuery<string>($"SELECT State AS Value FROM LocalBusinessRelationships WHERE BusinessId={id} AND Mobile={national}").SingleOrDefaultAsync(ct);
            if(existing is "granted" or "rejected" or "revoked") return Results.Conflict();
            if(existing is null) await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO LocalBusinessRelationships(BusinessId,Mobile,State,RequestedUtc) VALUES({id},{national},'pending',{Now()}) ON CONFLICT(BusinessId,Mobile) DO NOTHING",ct);
            await tx.CommitAsync(ct); return Results.NoContent();
        }).RequireAuthorization(p=>p.RequireRole("provider"));
        api.MapGet("/customer/relationships",async Task<IResult> (ClaimsPrincipal user,WorkspaceDb db,CancellationToken ct)=>{
            var mobile=WorkspaceIdentity.Mobile(user);
            if(string.IsNullOrEmpty(mobile))return Results.Forbid();
            return Results.Ok(await db.Database.SqlQuery<CustomerRequest>($"SELECT CAST(r.Id AS TEXT) AS RelationshipId,CAST(r.BusinessId AS TEXT) AS BusinessId,b.Name AS BusinessName,r.State,r.RequestedUtc FROM LocalBusinessRelationships r JOIN DemoBusinesses b ON b.Id=r.BusinessId WHERE r.Mobile={mobile} ORDER BY r.Id DESC").ToListAsync(ct));
        }).RequireAuthorization(p=>p.RequireRole("customer"));
        api.MapPost("/customer/relationships/{id:int}/decision",async Task<IResult> (int id,DecisionInput input,ClaimsPrincipal user,WorkspaceDb db,CancellationToken ct)=>{
            var mobile=WorkspaceIdentity.Mobile(user);
            if(string.IsNullOrEmpty(mobile))return Results.Forbid();
            if(input.State is not ("granted" or "rejected" or "revoked"))return Results.BadRequest();
            await using var tx=await db.Database.BeginTransactionAsync(ct);
            var request=await db.Database.SqlQuery<Relationship>($"SELECT Id,BusinessId,Mobile,State,ClientId FROM LocalBusinessRelationships WHERE Id={id} AND Mobile={mobile}").SingleOrDefaultAsync(ct);
            if(request is null)return Results.NotFound();
            if(request.State==input.State)return Results.NoContent();
            if((input.State is "granted" or "rejected") ? request.State!="pending" : request.State!="granted")return Results.Conflict();
            int? clientId=request.ClientId;
            if(input.State=="granted")
            {
                var existingClient=await db.Database.SqlQuery<int>($"SELECT m.ClientId AS Value FROM DemoClientMobiles m JOIN DemoClients c ON c.Id=m.ClientId AND c.BusinessId=m.BusinessId WHERE m.BusinessId={request.BusinessId} AND m.Mobile={mobile}").SingleOrDefaultAsync(ct);
                clientId=existingClient==0?null:existingClient;
                if(clientId is null)
                {
                    var name=user.FindFirstValue(ClaimTypes.Name)??"کاربر پرتایم";
                    await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoClients(BusinessId,Name) VALUES({request.BusinessId},{name})",ct);
                    clientId=await db.Database.SqlQueryRaw<int>("SELECT last_insert_rowid() AS Value").SingleAsync(ct);
                    await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoClientMobiles(ClientId,BusinessId,Mobile) VALUES({clientId.Value},{request.BusinessId},{mobile})",ct);
                }
                else
                {
                    // A previously entered unverified display name is not authoritative.
                    var name=user.FindFirstValue(ClaimTypes.Name)??"کاربر پرتایم";
                    await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE DemoClients SET Name={name} WHERE Id={clientId.Value} AND BusinessId={request.BusinessId}",ct);
                }
                await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO LocalGrantedClients(ClientId) VALUES({clientId.Value}) ON CONFLICT(ClientId) DO NOTHING",ct);
            }
            else if(input.State=="revoked"&&clientId is int grantedClient)
            {
                // Remove only the active access marker, retaining the account, relationship and history.
                await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM LocalGrantedClients WHERE ClientId={grantedClient}",ct);
            }
            await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE LocalBusinessRelationships SET State={input.State},ClientId={clientId},DecidedUtc={Now()} WHERE Id={id} AND Mobile={mobile}",ct);
            await tx.CommitAsync(ct);return Results.NoContent();
        }).RequireAuthorization(p=>p.RequireRole("customer"));
    }
}
