using Microsoft.AspNetCore.Http.HttpResults;
using PerTime.Identity;

internal static class IdentityEndpoints
{
    public static void MapIdentityEndpoints(this WebApplication app)
    {
        app.MapPost("/api/v1/identity/mobile-format", ValidateMobileFormat)
            .WithTags("Identity")
            .WithSummary("Validate the syntax of an Iranian mobile number");
    }

    private static Results<NoContent, ValidationProblem> ValidateMobileFormat(
        MobileFormatRequest request, HttpContext context)
    {
        context.Response.Headers.CacheControl = "no-store";
        if (!IranianMobileNumber.TryParse(request.Mobile, out _))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["mobile"] = ["Enter an Iranian mobile number in national or international format."]
            });
        }

        return TypedResults.NoContent();
    }
}

internal sealed record MobileFormatRequest(string? Mobile);
