using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using PerTime.Identity;
using PerTime.Api;

// Local acceptance membership. The production consent store and routes remain unchanged.
internal static class WorkspaceConsent
{
    private sealed record InviteInput(string? Mobile);
    private sealed record DecisionInput(string? State);
    private sealed record CustomerRequest(string RelationshipId,string BusinessId,string BusinessName,string State,string RequestedUtc,string Direction);
    private sealed record ProviderRequest(string Id,string State,string MobileHint,string RequestedUtc,string Direction);
    private sealed record Relationship(int Id,int BusinessId,string Mobile,string State,int? ClientId,string Direction,string? CustomerActor);
    private sealed record CustomerRequestInput(int BusinessId);
    private sealed record VerifiedCustomer(string Id,string DisplayName);
    internal static bool IsLegacyProvider(ClaimsPrincipal user)=>WorkspaceIdentity.Owner(user)=="provider-demo";
    private static string Now()=>DateTime.UtcNow.ToString("O",CultureInfo.InvariantCulture);
    private static Task<bool> Owns(WorkspaceDb db,int id,ClaimsPrincipal user,CancellationToken ct)=>db.Database.SqlQuery<int>($"SELECT Id AS Value FROM DemoBusinesses WHERE Id={id} AND Owner={WorkspaceIdentity.Owner(user)}").AnyAsync(ct);
    public static async Task Initialize(WorkspaceDb db)
    {
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS LocalBusinessRelationships(Id INTEGER PRIMARY KEY AUTOINCREMENT, BusinessId INTEGER NOT NULL REFERENCES DemoBusinesses(Id), Mobile TEXT NOT NULL, State TEXT NOT NULL CHECK(State IN ('pending','granted','rejected','revoked')), ClientId INTEGER NULL REFERENCES DemoClients(Id), RequestedUtc TEXT NOT NULL, DecidedUtc TEXT NULL, UNIQUE(BusinessId,Mobile))");
        if(await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM pragma_table_info('LocalBusinessRelationships') WHERE name='Direction'").SingleAsync()==0)
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE LocalBusinessRelationships ADD COLUMN Direction TEXT NOT NULL DEFAULT 'provider' CHECK(Direction IN ('provider','customer'))");
        if(await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM pragma_table_info('LocalBusinessRelationships') WHERE name='CustomerActor'").SingleAsync()==0)
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE LocalBusinessRelationships ADD COLUMN CustomerActor TEXT NULL REFERENCES LocalAcceptanceAccounts(Id) CHECK(Direction<>'customer' OR CustomerActor IS NOT NULL)");
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS LocalMembershipEvents(Id INTEGER PRIMARY KEY AUTOINCREMENT, RelationshipId INTEGER NOT NULL REFERENCES LocalBusinessRelationships(Id), Actor TEXT NOT NULL, Direction TEXT NOT NULL CHECK(Direction IN ('provider','customer')), State TEXT NOT NULL CHECK(State IN ('pending','granted','rejected','revoked')), CreatedUtc TEXT NOT NULL)");
        await db.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS IX_LocalBusinessRelationships_Mobile ON LocalBusinessRelationships(Mobile)");
        var now=Now();
        // Backfill the already consented synthetic seed once; never overwrite explicit decisions.
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO LocalBusinessRelationships(BusinessId,Mobile,State,ClientId,RequestedUtc,DecidedUtc) SELECT m.BusinessId,m.Mobile,'granted',m.ClientId,{now},{now} FROM LocalGrantedClients g JOIN DemoClientMobiles m ON m.ClientId=g.ClientId WHERE 1=1 ON CONFLICT(BusinessId,Mobile) DO NOTHING");
    }
    public static void Map(RouteGroupBuilder api)
    {
        api.MapGet("/businesses/{id:int}/relationships",async Task<IResult> (int id,ClaimsPrincipal user,WorkspaceDb db,CancellationToken ct)=>{
            if(!await Owns(db,id,user,ct)) return Results.NotFound();
            return Results.Ok(await db.Database.SqlQuery<ProviderRequest>($"SELECT CAST(Id AS TEXT) AS Id, State, '••••'||substr(Mobile,-4) AS MobileHint, RequestedUtc, Direction FROM LocalBusinessRelationships WHERE BusinessId={id} ORDER BY Id DESC").ToListAsync(ct));
        }).RequireAuthorization(p=>p.RequireRole("provider"));
        api.MapPost("/businesses/{id:int}/relationships",async Task<IResult> (int id,InviteInput input,ClaimsPrincipal user,WorkspaceDb db,CancellationToken ct)=>{
            if(!await Owns(db,id,user,ct)) return Results.NotFound();
            if(!IranianMobileNumber.TryParse(input.Mobile,out var mobile)) return Results.BadRequest();
            var national="0"+mobile.CanonicalValue[3..];
            await using var tx=await db.Database.BeginTransactionAsync(ct);
            var existing=await db.Database.SqlQuery<string>($"SELECT State AS Value FROM LocalBusinessRelationships WHERE BusinessId={id} AND Mobile={national}").SingleOrDefaultAsync(ct);
            if(existing is "granted" or "rejected" or "revoked") return Results.Conflict();
            if(existing is null)
            {
                var now=Now();
                var inserted=await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO LocalBusinessRelationships(BusinessId,Mobile,State,RequestedUtc) VALUES({id},{national},'pending',{now}) ON CONFLICT(BusinessId,Mobile) DO NOTHING",ct);
                if(inserted==1)await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO LocalMembershipEvents(RelationshipId,Actor,Direction,State,CreatedUtc) SELECT Id,{WorkspaceIdentity.Owner(user)},'provider','pending',{now} FROM LocalBusinessRelationships WHERE BusinessId={id} AND Mobile={national}",ct);
            }
            await WorkspaceNotifications.RecordMembershipInvite(db,id,national,ct);
            await tx.CommitAsync(ct); return Results.NoContent();
        }).RequireAuthorization(p=>p.RequireRole("provider"));
        api.MapPost("/customer/relationships/request",async Task<IResult> (CustomerRequestInput input,ClaimsPrincipal user,WorkspaceDb db,BookingRealtimeBus realtime,CancellationToken ct)=>{
            var mobile=WorkspaceIdentity.Mobile(user);var actor=WorkspaceIdentity.Owner(user);
            if(string.IsNullOrEmpty(mobile)||WorkspaceIdentity.IsLegacy(user))return Results.Forbid();
            if(input.BusinessId<=0)return Results.BadRequest();
            await using var tx=await db.Database.BeginTransactionAsync(ct);
            var id=input.BusinessId;
            var owner=await db.Database.SqlQuery<string>($"SELECT b.Owner AS Value FROM DemoBusinesses b JOIN DemoBusinessProfiles p ON p.BusinessId=b.Id WHERE b.Id={id} AND p.CategoryId IS NOT NULL").SingleOrDefaultAsync(ct);
            if(owner is null)return Results.NotFound();
            if(owner==actor)return Results.Conflict();
            var existing=await db.Database.SqlQuery<Relationship>($"SELECT Id,BusinessId,Mobile,State,ClientId,Direction,CustomerActor FROM LocalBusinessRelationships WHERE BusinessId={id} AND Mobile={mobile}").SingleOrDefaultAsync(ct);
            if(existing is not null)return existing.State=="pending"&&(existing.CustomerActor is null||existing.CustomerActor==actor)?Results.Ok(new{id=existing.Id.ToString(CultureInfo.InvariantCulture)}):Results.Conflict();
            var now=Now();
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO LocalBusinessRelationships(BusinessId,Mobile,State,RequestedUtc,Direction,CustomerActor) VALUES({id},{mobile},'pending',{now},'customer',{actor})",ct);
            var request=await db.Database.SqlQueryRaw<int>("SELECT last_insert_rowid() AS Value").SingleAsync(ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO LocalMembershipEvents(RelationshipId,Actor,Direction,State,CreatedUtc) VALUES({request},{actor},'customer','pending',{now})",ct);
            await WorkspaceNotifications.RecordCustomerMembershipRequest(db,request,ct);
            await tx.CommitAsync(ct);realtime.PublishMembership(actor,owner);return Results.Ok(new{id=request.ToString(CultureInfo.InvariantCulture)});
        }).RequireAuthorization(p=>p.RequireRole("customer"));
        api.MapPost("/businesses/{businessId:int}/relationships/{id:int}/decision",async Task<IResult> (int businessId,int id,DecisionInput input,ClaimsPrincipal user,WorkspaceDb db,BookingRealtimeBus realtime,CancellationToken ct)=>{
            if(input.State is not ("granted" or "rejected"))return Results.BadRequest();
            await using var tx=await db.Database.BeginTransactionAsync(ct);
            if(!await Owns(db,businessId,user,ct))return Results.NotFound();
            var request=await db.Database.SqlQuery<Relationship>($"SELECT Id,BusinessId,Mobile,State,ClientId,Direction,CustomerActor FROM LocalBusinessRelationships WHERE Id={id} AND BusinessId={businessId}").SingleOrDefaultAsync(ct);
            if(request is null)return Results.NotFound();
            if(request.Direction!="customer")return Results.Conflict();
            var account=await db.Database.SqlQuery<VerifiedCustomer>($"SELECT Id,DisplayName FROM LocalAcceptanceAccounts WHERE Id={request.CustomerActor} AND Mobile='+98'||substr({request.Mobile},2)").SingleOrDefaultAsync(ct);
            if(account is null)return Results.NotFound();
            if(account.Id==WorkspaceIdentity.Owner(user))return Results.Conflict();
            if(request.State==input.State)return Results.NoContent();
            if(request.State!="pending")return Results.Conflict();
            int? clientId=request.ClientId;
            if(input.State=="granted")clientId=await Grant(db,request,account.DisplayName,ct);
            var now=Now();
            await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE LocalBusinessRelationships SET State={input.State},ClientId={clientId},DecidedUtc={now} WHERE Id={id} AND BusinessId={businessId}",ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO LocalMembershipEvents(RelationshipId,Actor,Direction,State,CreatedUtc) VALUES({id},{WorkspaceIdentity.Owner(user)},'customer',{input.State},{now})",ct);
            await WorkspaceNotifications.RecordMembershipDecision(db,id,account.Id,input.State,now,ct);
            await tx.CommitAsync(ct);realtime.PublishMembership(account.Id,WorkspaceIdentity.Owner(user));return Results.NoContent();
        }).RequireAuthorization(p=>p.RequireRole("provider"));
        api.MapGet("/customer/relationships",async Task<IResult> (ClaimsPrincipal user,WorkspaceDb db,CancellationToken ct)=>{
            var mobile=WorkspaceIdentity.Mobile(user);
            if(string.IsNullOrEmpty(mobile))return Results.Forbid();
            return Results.Ok(await db.Database.SqlQuery<CustomerRequest>($"SELECT CAST(r.Id AS TEXT) AS RelationshipId,CAST(r.BusinessId AS TEXT) AS BusinessId,b.Name AS BusinessName,r.State,r.RequestedUtc,r.Direction FROM LocalBusinessRelationships r JOIN DemoBusinesses b ON b.Id=r.BusinessId WHERE r.Mobile={mobile} AND (r.CustomerActor IS NULL OR r.CustomerActor={WorkspaceIdentity.Owner(user)}) ORDER BY r.Id DESC").ToListAsync(ct));
        }).RequireAuthorization(p=>p.RequireRole("customer"));
        api.MapPost("/customer/relationships/{id:int}/decision",async Task<IResult> (int id,DecisionInput input,ClaimsPrincipal user,WorkspaceDb db,BookingRealtimeBus realtime,CancellationToken ct)=>{
            var mobile=WorkspaceIdentity.Mobile(user);
            if(string.IsNullOrEmpty(mobile))return Results.Forbid();
            if(input.State is not ("granted" or "rejected" or "revoked"))return Results.BadRequest();
            await using var tx=await db.Database.BeginTransactionAsync(ct);
            var request=await db.Database.SqlQuery<Relationship>($"SELECT Id,BusinessId,Mobile,State,ClientId,Direction,CustomerActor FROM LocalBusinessRelationships WHERE Id={id} AND Mobile={mobile} AND (CustomerActor IS NULL OR CustomerActor={WorkspaceIdentity.Owner(user)})").SingleOrDefaultAsync(ct);
            if(request is null)return Results.NotFound();
            if(request.Direction=="customer"&&input.State!="revoked")return Results.Conflict();
            if(request.State==input.State)return Results.NoContent();
            if((input.State is "granted" or "rejected") ? request.State!="pending" : request.State!="granted")return Results.Conflict();
            int? clientId=request.ClientId;
            if(input.State=="granted")
            {
                clientId=await Grant(db,request,user.FindFirstValue(ClaimTypes.Name)??"کاربر پرتایم",ct);
            }
            else if(input.State=="revoked"&&clientId is int grantedClient)
            {
                // Remove only the active access marker, retaining the account, relationship and history.
                await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM LocalGrantedClients WHERE ClientId={grantedClient}",ct);
            }
            var decidedUtc=Now();
            await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE LocalBusinessRelationships SET State={input.State},ClientId={clientId},DecidedUtc={decidedUtc} WHERE Id={id} AND Mobile={mobile}",ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO LocalMembershipEvents(RelationshipId,Actor,Direction,State,CreatedUtc) VALUES({id},{WorkspaceIdentity.Owner(user)},{request.Direction},{input.State},{decidedUtc})",ct);
            await WorkspaceNotifications.RecordMembershipDecision(db,id,WorkspaceIdentity.Owner(user),input.State,decidedUtc,ct);
            var owner=await db.Database.SqlQuery<string>($"SELECT Owner AS Value FROM DemoBusinesses WHERE Id={request.BusinessId}").SingleAsync(ct);
            await tx.CommitAsync(ct);realtime.PublishMembership(WorkspaceIdentity.Owner(user),owner);return Results.NoContent();
        }).RequireAuthorization(p=>p.RequireRole("customer"));
    }
    private static async Task<int> Grant(WorkspaceDb db,Relationship request,string name,CancellationToken ct)
    {
        var existingClient=await db.Database.SqlQuery<int>($"SELECT m.ClientId AS Value FROM DemoClientMobiles m JOIN DemoClients c ON c.Id=m.ClientId AND c.BusinessId=m.BusinessId WHERE m.BusinessId={request.BusinessId} AND m.Mobile={request.Mobile}").SingleOrDefaultAsync(ct);
        var clientId=existingClient;
        if(clientId==0)
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoClients(BusinessId,Name) VALUES({request.BusinessId},{name})",ct);
            clientId=await db.Database.SqlQueryRaw<int>("SELECT last_insert_rowid() AS Value").SingleAsync(ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoClientMobiles(ClientId,BusinessId,Mobile) VALUES({clientId},{request.BusinessId},{request.Mobile})",ct);
        }
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO LocalGrantedClients(ClientId) VALUES({clientId}) ON CONFLICT(ClientId) DO NOTHING",ct);
        return clientId;
    }
}
