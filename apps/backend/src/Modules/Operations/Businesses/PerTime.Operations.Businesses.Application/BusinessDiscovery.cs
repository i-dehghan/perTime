namespace PerTime.Operations;

public sealed record ExploreBusinessItem(Guid Id,string Name,string City,Guid? CategoryId,string? CategoryName,
    Guid? MainCategoryId,string? MainCategoryName,bool IsMember,bool IsSaved,bool HasPhoto,bool IsMuted,string? MembershipState=null,string? Direction=null);
public sealed record ExploreCategory(Guid? Id,string? Name);
public sealed record ExplorePage(IReadOnlyList<ExploreBusinessItem> Items,bool HasMore,IReadOnlyList<ExploreCategory> Categories);
public sealed record ExploreCriteria(int Take,Guid? AfterId,bool? AfterMember,string Phrase,Guid? Category,bool SavedOnly);

public interface IBusinessDiscoveryQueries
{
    Task<ExploreBusinessItem?> ProfileAsync(Guid account,Guid business,CancellationToken ct);
    Task<ExplorePage> ReadAsync(Guid account,ExploreCriteria criteria,CancellationToken ct);
}

/// <summary>Discovery validates and normalizes untrusted filter inputs before a provider query.
/// No authorization or private business details are inferred by the presentation layer.</summary>
public static class BusinessDiscovery
{
    public const int DefaultSize=12;
    public const int MaxSize=50;
    public static string Search(string? value) => (value ?? "").Trim().ToLowerInvariant()
        .Replace('ي','ی').Replace('ى','ی').Replace('ك','ک').Replace('\u200c',' ').Replace('\u200d',' ');

    public static ExploreCriteria? Parse(int? size,Guid? afterId,bool? afterMember,string? query,Guid? category,bool? savedOnly)
    {
        var take=size??DefaultSize;
        if(take is <1 or >MaxSize || afterId.HasValue!=afterMember.HasValue || afterId==Guid.Empty ||
            (query?.Length??0)>120 || category==Guid.Empty)return null;
        return new(take,afterId,afterMember,Search(query),category,savedOnly==true);
    }
}
