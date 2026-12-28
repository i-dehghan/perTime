using System.Security.Claims;
using PerTime.Operations;

/// <summary>Authenticated discovery of registered businesses, never customer data.</summary>
public static class CustomerExploreEndpoints
{
    internal static void MapExplore(this RouteGroupBuilder customer) => customer.MapGet("/explore", Read);

    private static async Task<IResult> Read(HttpContext http, int? size, Guid? afterId, bool? afterMember,
        string? query, Guid? category, bool? savedOnly, CancellationToken ct)
    {
        if (!Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier), out var account)) return Results.Unauthorized();
        if (http.RequestServices.GetService<IBusinessDiscoveryQueries>() is not { } queries) return Results.StatusCode(503);
        var criteria=BusinessDiscovery.Parse(size,afterId,afterMember,query,category,savedOnly);
        return criteria is null ? Results.BadRequest() : Results.Ok(await queries.ReadAsync(account,criteria,ct));
    }
}
