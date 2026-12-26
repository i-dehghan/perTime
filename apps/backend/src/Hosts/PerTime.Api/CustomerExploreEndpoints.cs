using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using PerTime.Api;
using PerTime.Operations.Postgres;

/// <summary>Authenticated discovery of registered businesses, never customer data.
/// The existing member-only operations/booking/photo endpoints remain unchanged.</summary>
public static class CustomerExploreEndpoints
{
    internal const int DefaultSize = 12;
    internal const int MaxSize = 50;
    internal static string Search(string? value) => (value ?? "").Trim().ToLowerInvariant()
        .Replace('ي','ی').Replace('ى','ی').Replace('ك','ک').Replace('\u200c',' ').Replace('\u200d',' ');

    internal static void MapExplore(this RouteGroupBuilder customer)
    {
        customer.MapGet("/explore", Read);
    }

    private static async Task<IResult> Read(HttpContext http, int? size, Guid? afterId, bool? afterMember,
        string? query, Guid? category, bool? savedOnly, CancellationToken ct)
    {
        if (!Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier), out var account)) return Results.Unauthorized();
        if (http.RequestServices.GetService<TenantScope>() is not { } scope) return Results.StatusCode(503);
        var take = size ?? DefaultSize;
        if(take is < 1 or > MaxSize || afterId.HasValue != afterMember.HasValue || afterId == Guid.Empty ||
            (query?.Length ?? 0) > 120 || category == Guid.Empty) return Results.BadRequest();

        var memberships = scope.CustomerBusinesses(account);
        var eligible = scope.ExploreBusinesses(account);
        var rows = eligible.Select(b => new {
            b.Id,b.Name,b.City,b.CategoryId,
            CategoryName=scope.Categories.Where(c=>c.Id==b.CategoryId).Select(c=>c.Name).FirstOrDefault(),
            MainCategoryId=scope.Categories.Where(c=>c.Id==b.CategoryId).Select(c=>(Guid?)(c.ParentId??c.Id)).FirstOrDefault(),
            MainCategoryName=scope.Categories.Where(c=>c.Id==b.CategoryId).Select(c=>scope.Categories.Where(p=>p.Id==c.ParentId).Select(p=>p.Name).FirstOrDefault()??c.Name).FirstOrDefault(),
            IsMember=memberships.Any(m=>m.Id==b.Id),
            IsSaved=scope.SavedBusinesses(account).Any(s=>s.BusinessId==b.Id),
            HasPhoto=memberships.Any(m=>m.Id==b.Id)&&scope.BusinessPhotoIds.Contains(b.Id),
            IsMuted=scope.MutedBusinesses(account).Contains(b.Id)
        });
        // The entire eligible category list (not just the first page) powers the filter.
        var categories = await rows.Where(r=>r.MainCategoryId!=null)
            .Select(r=>new { Id=r.MainCategoryId, Name=r.MainCategoryName })
            .Distinct().OrderBy(r=>r.Name).ThenBy(r=>r.Id).ToListAsync(ct);
        var phrase = Search(query);
        if(phrase.Length!=0)rows=rows.Where(r=>(r.Name+" "+(r.CategoryName??"")+" "+(r.MainCategoryName??"")+" "+r.City)
            .ToLower().Replace("ي","ی").Replace("ى","ی").Replace("ك","ک").Replace("\u200c"," ").Replace("\u200d"," ").Contains(phrase));
        if(category.HasValue)rows=rows.Where(r=>r.MainCategoryId==category);
        if(savedOnly==true)rows=rows.Where(r=>r.IsSaved);
        if(afterId is Guid id)
            rows=afterMember==true
                ? rows.Where(r=>!r.IsMember||r.Id.CompareTo(id)>0)
                : rows.Where(r=>!r.IsMember&&r.Id.CompareTo(id)>0);
        var batch = await rows.OrderByDescending(r=>r.IsMember).ThenBy(r=>r.Id).Take(take+1).ToListAsync(ct);
        return Results.Ok(new { items=batch.Take(take), hasMore=batch.Count>take, categories });
    }

}
