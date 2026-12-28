using Microsoft.EntityFrameworkCore;
using PerTime.Operations;

namespace PerTime.Operations.Postgres;

public sealed class BusinessDiscoveryQueries(TenantScope scope) : IBusinessDiscoveryQueries
{
    public async Task<ExploreBusinessItem?> ProfileAsync(Guid account,Guid business,CancellationToken ct)
    {
        var memberships=scope.CustomerBusinesses(account);
        var own=scope.OwnConsentRequests(account);
        return await scope.ExploreBusinesses(account).Where(b=>b.Id==business).Select(b=>new ExploreBusinessItem(
            b.Id,b.Name,b.City,b.CategoryId,
            scope.Categories.Where(c=>c.Id==b.CategoryId).Select(c=>c.Name).FirstOrDefault(),
            scope.Categories.Where(c=>c.Id==b.CategoryId).Select(c=>(Guid?)(c.ParentId??c.Id)).FirstOrDefault(),
            scope.Categories.Where(c=>c.Id==b.CategoryId).Select(c=>scope.Categories.Where(p=>p.Id==c.ParentId).Select(p=>p.Name).FirstOrDefault()??c.Name).FirstOrDefault(),
            memberships.Any(m=>m.Id==b.Id),
            scope.SavedBusinesses(account).Any(s=>s.BusinessId==b.Id),
            memberships.Any(m=>m.Id==b.Id)&&scope.BusinessPhotoIds.Contains(b.Id),
            scope.MutedBusinesses(account).Contains(b.Id),
            own.Where(r=>r.BusinessId==b.Id).Select(r=>r.ConsentState).FirstOrDefault(),
            own.Where(r=>r.BusinessId==b.Id).Select(r=>r.Direction).FirstOrDefault())).SingleOrDefaultAsync(ct);
    }
    public async Task<ExplorePage> ReadAsync(Guid account,ExploreCriteria criteria,CancellationToken ct)
    {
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
            IsMuted=scope.MutedBusinesses(account).Contains(b.Id),
            MembershipState=scope.OwnConsentRequests(account).Where(r=>r.BusinessId==b.Id).Select(r=>r.ConsentState).FirstOrDefault(),
            Direction=scope.OwnConsentRequests(account).Where(r=>r.BusinessId==b.Id).Select(r=>r.Direction).FirstOrDefault()
        });
        // The entire eligible category list (not just the first page) powers the filter.
        var categories = await rows.Where(r=>r.MainCategoryId!=null)
            .Select(r=>new { Id=r.MainCategoryId, Name=r.MainCategoryName })
            .Distinct().OrderBy(r=>r.Name).ThenBy(r=>r.Id).ToListAsync(ct);
        var phrase = criteria.Phrase;
        if(phrase.Length!=0)rows=rows.Where(r=>(r.Name+" "+(r.CategoryName??"")+" "+(r.MainCategoryName??"")+" "+r.City)
            .ToLower().Replace("ي","ی").Replace("ى","ی").Replace("ك","ک").Replace("\u200c"," ").Replace("\u200d"," ").Contains(phrase));
        if(criteria.Category.HasValue)rows=rows.Where(r=>r.MainCategoryId==criteria.Category);
        if(criteria.SavedOnly)rows=rows.Where(r=>r.IsSaved);
        if(criteria.AfterId is Guid id)
            rows=criteria.AfterMember==true
                ? rows.Where(r=>!r.IsMember||r.Id.CompareTo(id)>0)
                : rows.Where(r=>!r.IsMember&&r.Id.CompareTo(id)>0);
        var batch = await rows.OrderByDescending(r=>r.IsMember).ThenBy(r=>r.Id).Take(criteria.Take+1).ToListAsync(ct);
        return new(batch.Take(criteria.Take).Select(r=>new ExploreBusinessItem(r.Id,r.Name,r.City,r.CategoryId,r.CategoryName,
            r.MainCategoryId,r.MainCategoryName,r.IsMember,r.IsSaved,r.HasPhoto,r.IsMuted,r.MembershipState,r.Direction)).ToList(),
            batch.Count>criteria.Take,categories.Select(r=>new ExploreCategory(r.Id,r.Name)).ToList());
    }
}
