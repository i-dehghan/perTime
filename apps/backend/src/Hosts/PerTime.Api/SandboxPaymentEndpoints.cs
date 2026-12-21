using System.Security.Claims;
using Npgsql;
using PerTime.Api;
using PerTime.Operations.Postgres;

namespace PerTime.Api
{
    internal static class SandboxPaymentConfiguration
    {
        public static bool Enabled(IConfiguration configuration,IWebHostEnvironment environment)
        {
            if(!configuration.GetValue<bool>("Payments:SandboxEnabled"))return false;
            if(!environment.IsDevelopment()&&!environment.IsStaging())
                throw new InvalidOperationException("Sandbox payments cannot be enabled in Production.");
            NpgsqlConnectionStringBuilder db;
            try{db=new(configuration.GetConnectionString("PerTime")??"");}
            catch(ArgumentException){throw new InvalidOperationException("Sandbox payments require an isolated PostgreSQL database.");}
            if(db.Host is not ("127.0.0.1" or "localhost" or "::1")||
               db.Database is not {Length:>0} name||
               !(name.StartsWith("pertime_sandbox_",StringComparison.Ordinal)||name.StartsWith("pertime_test_",StringComparison.Ordinal))||
               configuration.GetValue<bool>("Kavenegar:OtpEnabled")||configuration.GetValue<bool>("Kavenegar:ReminderEnabled")||
               configuration.GetValue<bool>("Kavenegar:ReconciliationEnabled"))
                throw new InvalidOperationException("Sandbox payments require isolated loopback PostgreSQL and disabled external SMS.");
            return true;
        }
    }
}

public static class SandboxPaymentEndpoints
{
    public static void MapSandboxPaymentEndpoints(this WebApplication app,bool enabled)
    {
        var group=app.MapGroup("/api/v1/operations/provider").WithTags("Payment checkout").RequireAuthorization(p=>p.RequireRole("provider"));
        group.MapGet("/payment-capabilities",()=>Results.Ok(new{sandboxEnabled=enabled}));
        // No mutation/decision route is registered in the production host.
        if(!enabled)return;
        group.MapPost("/businesses/{businessId:guid}/payment-checkout",async(Guid businessId,CheckoutRequest request,HttpContext context,CancellationToken ct)=>{
            if(!AccountAuthentication.IsWriteRequest(context))return Results.StatusCode(403);
            if(!Resolve(context,out var actor,out var service))return Results.StatusCode(503);
            var result=await service!.InitiateAsync(actor,businessId,request.RequestId,request.Purpose,request.AmountRial,request.PlanId,ct);
            return result.Outcome==PaymentOutcome.Saved&&result.Id is Guid id?Results.Ok(new{intentId=id}):Error(result.Outcome);
        });
        group.MapGet("/payment-checkout/{id:guid}",async(Guid id,HttpContext context,CancellationToken ct)=>{
            if(!Resolve(context,out var actor,out var service))return Results.StatusCode(503);
            var view=await service!.CheckoutAsync(actor,id,ct);return view is null?Results.NotFound():Results.Ok(view);
        });
        group.MapPost("/payment-checkout/{id:guid}/decision",async(Guid id,DecisionRequest request,HttpContext context,CancellationToken ct)=>{
            if(!AccountAuthentication.IsWriteRequest(context))return Results.StatusCode(403);
            if(!Resolve(context,out var actor,out var service))return Results.StatusCode(503);
            var result=await service!.DecideAsync(actor,id,request.Decision,ct);
            if(result!=PaymentOutcome.Saved)return Error(result);
            var view=await service.CheckoutAsync(actor,id,ct);return view is null?Results.NotFound():Results.Ok(view);
        });
    }
    private static bool Resolve(HttpContext http,out Guid actor,out SandboxPayments? service)
    {
        service=http.RequestServices.GetService<SandboxPayments>();
        return Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier),out actor)&&service is not null;
    }
    private static IResult Error(PaymentOutcome outcome)=>outcome switch
    {
        PaymentOutcome.NotFound=>Results.NotFound(),
        PaymentOutcome.Conflict=>Results.Conflict(),
        PaymentOutcome.Unverified=>Results.Conflict(),
        _=>Results.BadRequest()
    };
    private sealed record CheckoutRequest(Guid RequestId,string? Purpose,string? AmountRial,Guid? PlanId);
    private sealed record DecisionRequest(string? Decision);
}
