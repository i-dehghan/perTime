using System.Security.Claims;
using PerTime.Operations.Postgres;
using PerTime.Api;

public static class WalletEndpoints
{
    public static void MapWalletEndpoints(this WebApplication app)
    {
        app.MapGet("/api/v1/operations/provider/businesses/{businessId:guid}/sms-wallet",
            (Guid businessId,int? page,int? size,HttpContext http,CancellationToken ct)=>Read(http,businessId,false,page,size,ct))
            .WithTags("SMS wallet").RequireAuthorization(p=>p.RequireRole("provider"));
        app.MapGet("/api/v1/operations/admin/businesses/{businessId:guid}/sms-wallet",
            (Guid businessId,int? page,int? size,HttpContext http,CancellationToken ct)=>Read(http,businessId,true,page,size,ct))
            .WithTags("SMS wallet").RequireAuthorization(p=>p.RequireRole("admin"));
        app.MapGet("/api/v1/operations/admin/sms-tariff",ReadTariff)
            .WithTags("SMS wallet").RequireAuthorization(p=>p.RequireRole("admin"));
        app.MapGet("/api/v1/operations/provider/sms-tariff",ReadTariff)
            .WithTags("SMS wallet").RequireAuthorization(p=>p.RequireRole("provider"));
        app.MapPost("/api/v1/operations/admin/sms-tariff",SaveTariff)
            .WithTags("SMS wallet").RequireAuthorization(p=>p.RequireRole("admin"));
    }
    private sealed record TariffRequest(string? AmountRial);
    private static async Task<IResult> ReadTariff(HttpContext http,CancellationToken ct)
    {
        if(http.RequestServices.GetService<SmsTariffs>() is not { } tariffs)return Results.StatusCode(503);
        return Results.Ok(new{tariff=await tariffs.CurrentAsync(ct)});
    }
    private static async Task<IResult> SaveTariff(TariffRequest request,HttpContext http,CancellationToken ct)
    {
        if(!AccountAuthentication.IsWriteRequest(http))return Results.StatusCode(403);
        if(!Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier),out var actor)||http.RequestServices.GetService<SmsTariffs>() is not { } tariffs)return Results.StatusCode(503);
        var result=await tariffs.SaveAsync(actor,request.AmountRial,ct);
        return result is null?Results.BadRequest():Results.Ok(new{tariff=result});
    }
    private static async Task<IResult> Read(HttpContext http,Guid business,bool admin,int? page,int? size,CancellationToken ct)
    {
        var number=page??1;var limit=size??50;
        if(number is <1 or >10000||limit is <1 or >100)return Results.BadRequest();
        if(!Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier),out var actor)||http.RequestServices.GetService<SmsWallet>() is not { } wallet)return Results.StatusCode(503);
        var value=await wallet.ReadAsync(actor,business,admin,number,limit,ct);
        return value is null?Results.NotFound():Results.Ok(value);
    }
}
