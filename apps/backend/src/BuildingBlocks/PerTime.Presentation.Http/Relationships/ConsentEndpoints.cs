using PerTime.Operations;
using System.Security.Claims;
using PerTime.Api;
using PerTime.Identity;

public static class ConsentEndpoints
{
    public static void MapConsentEndpoints(this WebApplication app)
    {
        var provider=app.MapGroup("/api/v1/operations/provider/businesses/{businessId:guid}/relationships").WithTags("Customer consent")
            .RequireAuthorization(p=>p.RequireRole("provider"));
        var customer=app.MapGroup("/api/v1/operations/customer/relationships").WithTags("Customer consent")
            .RequireAuthorization(p=>p.RequireRole("customer"));
        provider.MapGet("",async (Guid businessId,HttpContext http,CancellationToken ct)=>{
            if(!Resolve(http,out var actor,out var consent))return Results.StatusCode(503);
            var requests=await consent!.ProviderRequestsAsync(actor,businessId,ct);return requests is null?Results.NotFound():Results.Ok(requests);
        });
        provider.MapPost("",async (Guid businessId,RequestInput input,HttpContext http,CancellationToken ct)=>{
            if(!AccountAuthentication.IsWriteRequest(http))return Results.StatusCode(403);
            if(!Resolve(http,out var actor,out var consent))return Results.StatusCode(503);
            if(!IranianMobileNumber.TryParse(input.Mobile,out var mobile))return Results.BadRequest();
            return Result(await consent!.RequestAsync(actor,businessId,mobile.CanonicalValue,ct),http);
        });
        customer.MapPost("/request",async (CustomerRequestInput input,HttpContext http,CancellationToken ct)=>{
            if(!AccountAuthentication.IsWriteRequest(http))return Results.StatusCode(403);
            if(!Resolve(http,out var actor,out var consent))return Results.StatusCode(503);
            return Result(await consent!.RequestByCustomerAsync(actor,input.BusinessId,ct),http);
        });
        provider.MapPost("/{id:guid}/decision",async (Guid businessId,Guid id,DecisionInput input,HttpContext http,CancellationToken ct)=>{
            if(!AccountAuthentication.IsWriteRequest(http))return Results.StatusCode(403);
            if(!Resolve(http,out var actor,out var consent))return Results.StatusCode(503);
            return Result(await consent!.DecideByProviderAsync(actor,businessId,id,input.State??"",ct),http);
        });
        provider.MapPost("/qr/issue",async (Guid businessId,HttpContext http,CancellationToken ct)=>{
            if(!AccountAuthentication.IsWriteRequest(http))return Results.StatusCode(403);
            if(!Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier),out var actor)||http.RequestServices.GetService<RelationshipQrUseCases>() is not { } tokens)
                return Results.StatusCode(503);
            var grant=await tokens.IssueInvitationAsync(actor,businessId,ct);return grant is null?Results.NotFound():Results.Ok(grant);
        }).RequireRateLimiting("membership-invite");
        customer.MapPost("/qr/redeem",async (QrInput input,HttpContext http,CancellationToken ct)=>{
            if(!AccountAuthentication.IsWriteRequest(http))return Results.StatusCode(403);
            if(!Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier),out var actor)||http.RequestServices.GetService<RelationshipQrUseCases>() is not { } tokens)
                return Results.StatusCode(503);
            return Result(await tokens.RedeemInvitationAsync(actor,input.Code,ct),http);
        }).RequireRateLimiting("membership-invite");
        customer.MapGet("",async (HttpContext http,CancellationToken ct)=>{
            if(!Resolve(http,out var actor,out var consent))return Results.StatusCode(503);
            return Results.Ok(await consent!.CustomerRequestsAsync(actor,ct));
        });
        customer.MapPost("/{id:guid}/decision",async (Guid id,DecisionInput input,HttpContext http,CancellationToken ct)=>{
            if(!AccountAuthentication.IsWriteRequest(http))return Results.StatusCode(403);
            if(!Resolve(http,out var actor,out var consent))return Results.StatusCode(503);
            return Result(await consent!.DecideAsync(actor,id,input.State??"",ct),http);
        });
    }
    private static bool Resolve(HttpContext http,out Guid actor,out ConsentUseCases? consent)
    {
        consent=http.RequestServices.GetService<ConsentUseCases>();
        return Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier),out actor)&&consent is not null;
    }
    private static IResult Result(ConsentResult r,HttpContext http)
    {
        if(r.Outcome==ConsentOutcome.Saved&&r.Change is { } change)
            http.RequestServices.GetService<BookingRealtimeBus>()?.PublishMembership(change.Customer.ToString(),change.Provider.ToString());
        return r.Outcome switch
        {
        ConsentOutcome.Saved=>Results.Ok(new{id=r.RelationshipId}),
        ConsentOutcome.NotFound=>Results.NotFound(),
        ConsentOutcome.Conflict=>Results.Conflict(),
        _=>Results.BadRequest()
        };
    }
    private sealed record CustomerRequestInput(Guid BusinessId);
    private sealed record RequestInput(string? Mobile);
    private sealed record DecisionInput(string? State);
    private sealed record QrInput(string? Code);
}
