using PerTime.Operations;
using System.Security.Claims;
using PerTime.Api;

public static class CheckInEndpoints
{
    public static void MapCheckInEndpoints(this WebApplication app)
    {
        var customer=app.MapGroup("/api/v1/operations/customer/businesses/{businessId:guid}/check-in").WithTags("Customer check-in")
            .RequireAuthorization(p=>p.RequireRole("customer")).RequireRateLimiting("check-in");
        var provider=app.MapGroup("/api/v1/operations/provider/businesses/{businessId:guid}/check-in").WithTags("Provider check-in")
            .RequireAuthorization(p=>p.RequireRole("provider")).RequireRateLimiting("check-in");
        customer.MapPost("/issue",async (Guid businessId,HttpContext context,CancellationToken ct)=>{
            if(!AccountAuthentication.IsWriteRequest(context))return Results.StatusCode(403);
            if(!Resolve(context,out var actor,out var tokens))return Results.StatusCode(503);
            var grant=await tokens!.IssueCheckInAsync(actor,businessId,ct);
            return grant is null?Results.NotFound():Results.Ok(grant);
        });
        provider.MapPost("/redeem",async (Guid businessId,RedeemRequest input,HttpContext context,CancellationToken ct)=>{
            if(!AccountAuthentication.IsWriteRequest(context))return Results.StatusCode(403);
            if(!Resolve(context,out var actor,out var tokens))return Results.StatusCode(503);
            var receipt=await tokens!.RedeemCheckInAsync(actor,businessId,input.Code,ct);
            return receipt is null?Results.NotFound():Results.Ok(receipt);
        });
    }
    private static bool Resolve(HttpContext context,out Guid actor,out RelationshipQrUseCases? tokens)
    {
        tokens=context.RequestServices.GetService<RelationshipQrUseCases>();
        return Guid.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier),out actor)&&tokens is not null;
    }
    private sealed record RedeemRequest(string? Code);
}
