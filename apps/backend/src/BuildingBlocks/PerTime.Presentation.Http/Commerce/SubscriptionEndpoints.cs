using PerTime.Operations;
using System.Security.Claims;
using PerTime.Api;

public static class SubscriptionEndpoints
{
    public static void MapSubscriptionEndpoints(this WebApplication app)
    {
        var admin=app.MapGroup("/api/v1/operations/admin").WithTags("Subscriptions").RequireAuthorization(p=>p.RequireRole("admin"));
        var provider=app.MapGroup("/api/v1/operations/provider").WithTags("Subscriptions").RequireAuthorization(p=>p.RequireRole("provider"));
        admin.MapGet("/plans",async (HttpContext http,CancellationToken ct)=> Resolve(http,out _,out var service)?Results.Ok(await service!.PlansAsync(false,ct)):Results.StatusCode(503));
        admin.MapGet("/subscription-businesses",async (HttpContext http,CancellationToken ct)=>{
            if(!Resolve(http,out var actor,out var service))return Results.StatusCode(503);
            var businesses=await service!.BusinessesAsync(actor,ct);return businesses is null?Results.NotFound():Results.Ok(businesses);
        });
        provider.MapGet("/plans",async (HttpContext http,CancellationToken ct)=> Resolve(http,out _,out var service)?Results.Ok(await service!.PlansAsync(true,ct)):Results.StatusCode(503));
        admin.MapPost("/plans",async (PlanInput input,HttpContext http,CancellationToken ct)=>{
            if(!AccountAuthentication.IsWriteRequest(http))return Results.StatusCode(403);
            if(!Resolve(http,out var actor,out var service))return Results.StatusCode(503);
            return Result(await service!.SavePlanAsync(actor,null,input,ct));
        });
        admin.MapPost("/plans/{planId:guid}",async (Guid planId,PlanInput input,HttpContext http,CancellationToken ct)=>{
            if(!AccountAuthentication.IsWriteRequest(http))return Results.StatusCode(403);
            if(!Resolve(http,out var actor,out var service))return Results.StatusCode(503);
            return Result(await service!.SavePlanAsync(actor,planId,input,ct));
        });
        admin.MapPost("/businesses/{businessId:guid}/subscriptions",async (Guid businessId,GrantInput input,HttpContext http,CancellationToken ct)=>{
            if(!AccountAuthentication.IsWriteRequest(http))return Results.StatusCode(403);
            if(!Resolve(http,out var actor,out var service))return Results.StatusCode(503);
            return Result(await service!.GrantAsync(actor,businessId,input.PlanId,input.RequestId,ct));
        });
        admin.MapGet("/businesses/{businessId:guid}/subscriptions",(Guid businessId,HttpContext http,CancellationToken ct)=>History(http,businessId,true,ct));
        provider.MapGet("/businesses/{businessId:guid}/subscriptions",(Guid businessId,HttpContext http,CancellationToken ct)=>History(http,businessId,false,ct));
    }
    private static async Task<IResult> History(HttpContext http,Guid business,bool admin,CancellationToken ct)
    {
        if(!Resolve(http,out var actor,out var service))return Results.StatusCode(503);
        var rows=await service!.HistoryAsync(actor,business,admin,ct);
        return rows is null?Results.NotFound():Results.Ok(rows);
    }
    private static bool Resolve(HttpContext http,out Guid actor,out SubscriptionUseCases? service)
    {
        service=http.RequestServices.GetService<SubscriptionUseCases>();
        return Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier),out actor)&&service is not null;
    }
    private static IResult Result(SubscriptionResult r)=>r.Outcome switch
    {
        SubscriptionOutcome.Saved=>Results.Ok(new{id=r.Id}),
        SubscriptionOutcome.NotFound=>Results.NotFound(),
        SubscriptionOutcome.Conflict=>Results.Conflict(),
        _=>Results.BadRequest()
    };
    private sealed record GrantInput(Guid PlanId,Guid RequestId);
}
