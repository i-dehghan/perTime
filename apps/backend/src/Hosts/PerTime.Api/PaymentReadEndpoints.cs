using System.Security.Claims;
using PerTime.Operations.Postgres;

public static class PaymentReadEndpoints
{
    public static void MapPaymentReadEndpoints(this WebApplication app)
    {
        foreach(var role in new[]{"provider","admin"})
        {
            app.MapGet("/api/v1/operations/"+role+"/businesses/{businessId:guid}/payments",async(Guid businessId,HttpContext context,int? page,int? size,CancellationToken ct)=>{
                var number=page??1;var limit=size??50;
                if(number is <1 or >10000||limit is <1 or >100)return Results.BadRequest();
                if(!Guid.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier),out var account)||
                   context.RequestServices.GetService<PaymentSettlement>() is not { } payments)return Results.StatusCode(503);
                var rows=await payments.HistoryAsync(account,businessId,role=="admin",number,limit,ct);
                return rows is null?Results.NotFound():Results.Ok(rows);
            }).WithTags("Verified payment records").RequireAuthorization(p=>p.RequireRole(role));
        }
    }
}
