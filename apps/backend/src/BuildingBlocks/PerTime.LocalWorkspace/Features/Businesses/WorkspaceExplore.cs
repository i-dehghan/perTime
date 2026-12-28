using PerTime.Operations;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;

// Local SQLite discovery is distinct from the existing member-only business API.
internal static class WorkspaceExplore
{
    internal static void Map(RouteGroupBuilder api)
    {
        api.MapGet("/customer/explore", Read).RequireAuthorization(p=>p.RequireRole("customer"));
        api.MapGet("/customer/explore/{businessId:int}",Profile).RequireAuthorization(p=>p.RequireRole("customer"));
    }

    private static async Task<IResult> Read(ClaimsPrincipal user, WorkspaceDb db, int? size, int? afterId, bool? afterMember,
        string? query, int? category, bool? savedOnly, CancellationToken ct)
    {
        var mobile=WorkspaceIdentity.Mobile(user);
        if(string.IsNullOrEmpty(mobile))return Results.Forbid();
        var take=size??BusinessDiscovery.DefaultSize;
        if(take is <1 or >BusinessDiscovery.MaxSize||afterId.HasValue!=afterMember.HasValue||afterId is <=0||
           (query?.Length??0)>120||category is <=0)return Results.BadRequest();
        var phrase=BusinessDiscovery.Search(query);
        var owner=WorkspaceIdentity.Owner(user);
        var legacy=WorkspaceIdentity.IsLegacy(user);
        // Membership is computed from exactly the grant predicate of the old member-only API.
        // Public rows expose only registered businesses, never photos/settings or address.
        var batch=await db.Database.SqlQuery<ExploreRow>($"""
            WITH rows AS (
                SELECT b.Id,b.Name,COALESCE(p.City,'') AS City,p.CategoryId,
                    COALESCE(cat.Name,'') AS CategoryName,
                    EXISTS(SELECT 1 FROM DemoClientMobiles m JOIN DemoClients c ON c.Id=m.ClientId AND c.BusinessId=m.BusinessId
                        WHERE m.BusinessId=b.Id AND m.Mobile={mobile} AND ({legacy} OR EXISTS(SELECT 1 FROM LocalGrantedClients g WHERE g.ClientId=c.Id))) AS IsMember,
                    EXISTS(SELECT 1 FROM LocalBusinessPhotos img WHERE img.BusinessId=b.Id) AS PhotoExists,
                    COALESCE(s.Enabled,1) AS Enabled
                FROM DemoBusinesses b LEFT JOIN DemoBusinessProfiles p ON p.BusinessId=b.Id
                LEFT JOIN DemoCategories cat ON cat.Id=p.CategoryId
                LEFT JOIN DemoCustomerBusinessSettings s ON s.BusinessId=b.Id AND s.CustomerId={owner}
            )
            SELECT Id,Name,City,CategoryId,CategoryName,CategoryId AS MainCategoryId,CategoryName AS MainCategoryName,IsMember,
                0 AS IsSaved,(IsMember AND PhotoExists) AS HasPhoto,(IsMember AND NOT Enabled) AS IsMuted
            FROM rows WHERE (IsMember OR CategoryId IS NOT NULL) AND NOT {savedOnly==true}
              AND ({category} IS NULL OR CategoryId={category})
              AND instr(lower(replace(replace(replace(replace(replace(Name||' '||CategoryName||' '||CategoryName||' '||City,'ي','ی'),'ى','ی'),'ك','ک'),'‌',' '),'‍',' ')),{phrase})>0
              AND ({afterId} IS NULL OR ({afterMember==true} AND NOT IsMember) OR (IsMember={afterMember==true} AND Id>{afterId}))
            ORDER BY IsMember DESC,Id LIMIT {take+1}
            """).ToListAsync(ct);
        var categories=await db.Database.SqlQueryRaw<Category>("SELECT Id,Name FROM DemoCategories ORDER BY Name,Id").ToListAsync(ct);
        var states=await States(user,db,batch.Take(take).Select(r=>r.Id).ToArray(),ct);
        return Results.Ok(new {items=batch.Take(take).Select(r=>WithState(r,states)),hasMore=batch.Count>take,categories});
    }

    private sealed record OwnRequest(int BusinessId,string State,string Direction);
    private static async Task<Dictionary<int,OwnRequest>> States(ClaimsPrincipal user,WorkspaceDb db,int[] ids,CancellationToken ct)
    {
        if(WorkspaceIdentity.IsLegacy(user)||ids.Length==0)return new();
        var rows=await db.Database.SqlQuery<OwnRequest>($"SELECT BusinessId,State,Direction FROM LocalBusinessRelationships WHERE Mobile={WorkspaceIdentity.Mobile(user)} AND (CustomerActor IS NULL OR CustomerActor={WorkspaceIdentity.Owner(user)})").Where(r=>ids.Contains(r.BusinessId)).ToListAsync(ct);
        return rows.ToDictionary(r=>r.BusinessId);
    }
    private static object WithState(ExploreRow row,Dictionary<int,OwnRequest> states)
    {
        states.TryGetValue(row.Id,out var state);
        return new {row.Id,row.Name,row.City,row.CategoryId,row.CategoryName,row.MainCategoryId,row.MainCategoryName,
            row.IsMember,row.IsSaved,row.HasPhoto,row.IsMuted,MembershipState=state?.State,Direction=state?.Direction};
    }
    private static async Task<IResult> Profile(int businessId,ClaimsPrincipal user,WorkspaceDb db,CancellationToken ct)
    {
        var mobile=WorkspaceIdentity.Mobile(user);
        if(string.IsNullOrEmpty(mobile))return Results.Forbid();
        var legacy=WorkspaceIdentity.IsLegacy(user);var owner=WorkspaceIdentity.Owner(user);
        var row=await db.Database.SqlQuery<ExploreRow>($"""
            WITH rows AS (
                SELECT b.Id,b.Name,COALESCE(p.City,'') AS City,p.CategoryId,COALESCE(cat.Name,'') AS CategoryName,
                    EXISTS(SELECT 1 FROM DemoClientMobiles m JOIN DemoClients c ON c.Id=m.ClientId AND c.BusinessId=m.BusinessId
                      WHERE m.BusinessId=b.Id AND m.Mobile={mobile} AND ({legacy} OR EXISTS(SELECT 1 FROM LocalGrantedClients g WHERE g.ClientId=c.Id))) AS IsMember,
                    EXISTS(SELECT 1 FROM LocalBusinessPhotos img WHERE img.BusinessId=b.Id) AS PhotoExists,
                    COALESCE(s.Enabled,1) AS Enabled
                FROM DemoBusinesses b LEFT JOIN DemoBusinessProfiles p ON p.BusinessId=b.Id
                LEFT JOIN DemoCategories cat ON cat.Id=p.CategoryId
                LEFT JOIN DemoCustomerBusinessSettings s ON s.BusinessId=b.Id AND s.CustomerId={owner}
                WHERE b.Id={businessId})
            SELECT Id,Name,City,CategoryId,CategoryName,CategoryId AS MainCategoryId,CategoryName AS MainCategoryName,IsMember,
                0 AS IsSaved,(IsMember AND PhotoExists) AS HasPhoto,(IsMember AND NOT Enabled) AS IsMuted
            FROM rows WHERE IsMember OR CategoryId IS NOT NULL
            """).SingleOrDefaultAsync(ct);
        return row is null?Results.NotFound():Results.Ok(WithState(row,await States(user,db,[businessId],ct)));
    }
    internal sealed record ExploreRow(int Id,string Name,string City,int? CategoryId,string CategoryName,
        int? MainCategoryId,string MainCategoryName,bool IsMember,bool IsSaved,bool HasPhoto,bool IsMuted);
    internal sealed record Category(int Id,string Name);
}
