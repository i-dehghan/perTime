using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using PerTime.Api;
using PerTime.Operations.Postgres;

public static class OperationsReadEndpoints
{
    public static void MapOperationsReadEndpoints(this WebApplication app)
    {
        var provider = app.MapGroup("/api/v1/operations/provider").WithTags("Provider operations")
            .RequireAuthorization(policy => policy.RequireRole("provider"));
        var customer = app.MapGroup("/api/v1/operations/customer").WithTags("Customer operations")
            .RequireAuthorization(policy => policy.RequireRole("customer"));

        customer.MapExplore();
        customer.MapRecentBookings();

        provider.MapGet("/businesses", (HttpContext http, int? page, int? size, CancellationToken ct) =>
            Scoped(http, page, size, async (scope, account, skip, take) =>
                await scope.OwnedBusinesses(account).OrderBy(b => b.Name).ThenBy(b => b.Id).Skip(skip).Take(take)
                    .Select(b => new BusinessView(b.Id, b.Name, b.CategoryId, b.Province, b.City, b.Address, b.BookingCapacity, scope.Categories.Where(c => c.Id == b.CategoryId).Select(c => c.Name).FirstOrDefault(), false, scope.BusinessPhotoIds.Contains(b.Id),scope.Categories.Where(c=>c.Id==b.CategoryId).Select(c=>(Guid?)(c.ParentId??c.Id)).FirstOrDefault(),scope.Categories.Where(c=>c.Id==b.CategoryId).Select(c=>scope.Categories.Where(p=>p.Id==c.ParentId).Select(p=>p.Name).FirstOrDefault()??c.Name).FirstOrDefault(),false,b.Latitude,b.Longitude)).ToListAsync(ct)));
        customer.MapGet("/businesses", (HttpContext http, int? page, int? size, CancellationToken ct) =>
            Scoped(http, page, size, async (scope, account, skip, take) =>
                await scope.CustomerBusinesses(account).OrderBy(b => b.Name).ThenBy(b => b.Id).Skip(skip).Take(take)
                    .Select(b => new BusinessView(b.Id, b.Name, b.CategoryId, b.Province, b.City, b.Address, b.BookingCapacity, scope.Categories.Where(c => c.Id == b.CategoryId).Select(c => c.Name).FirstOrDefault(), scope.SavedBusinesses(account).Any(s=>s.BusinessId==b.Id),scope.BusinessPhotoIds.Contains(b.Id),scope.Categories.Where(c=>c.Id==b.CategoryId).Select(c=>(Guid?)(c.ParentId??c.Id)).FirstOrDefault(),scope.Categories.Where(c=>c.Id==b.CategoryId).Select(c=>scope.Categories.Where(p=>p.Id==c.ParentId).Select(p=>p.Name).FirstOrDefault()??c.Name).FirstOrDefault(),scope.MutedBusinesses(account).Contains(b.Id),b.Latitude,b.Longitude)).ToListAsync(ct)));

        customer.MapPost("/businesses/{businessId:guid}/saved",async (Guid businessId, SavedInput input,HttpContext http,CancellationToken ct)=>{
            if(!AccountAuthentication.IsWriteRequest(http))return Results.StatusCode(403);
            if(input.Saved is null)return Results.BadRequest();
            if(!Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier),out var account)||
                http.RequestServices.GetService<SavedBusinessPreferences>() is not { } saved)return Results.StatusCode(503);
            return await saved.SetAsync(account,businessId,input.Saved.Value,ct)?Results.NoContent():Results.NotFound();
        });

        provider.MapGet("/businesses/{businessId:guid}/customers", (Guid businessId, HttpContext http, int? page, int? size, CancellationToken ct) =>
            BusinessScoped(http, businessId, false, page, size, ct, async (scope, account, skip, take) =>
                await scope.ProviderCustomers(account, businessId).OrderBy(r => r.DisplayName).ThenBy(r => r.Id).Skip(skip).Take(take)
                    .Select(r => new CustomerView(r.Id, r.DisplayName, r.Mobile)).ToListAsync(ct)));

        provider.MapGet("/businesses/{businessId:guid}/visits", (Guid businessId, HttpContext http, int? page, int? size, CancellationToken ct) =>
            BusinessScoped(http, businessId, false, page, size, ct, async (scope, account, skip, take) =>
                await scope.ProviderVisits(account, businessId).OrderByDescending(v => v.VisitedOn).ThenBy(v => v.Id).Skip(skip).Take(take)
                    .Select(v => new ProviderVisitView(v.Id, v.CustomerRelationshipId, v.ServiceName, v.VisitedOn, v.ProviderDue, v.Note)).ToListAsync(ct)));

        customer.MapGet("/businesses/{businessId:guid}/visits", (Guid businessId, HttpContext http, int? page, int? size, CancellationToken ct) =>
            BusinessScoped(http, businessId, true, page, size, ct, async (scope, account, skip, take) =>
                await scope.CustomerVisits(account, businessId).OrderByDescending(v => v.VisitedOn).ThenBy(v => v.Id).Skip(skip).Take(take)
                    .Select(v => new CustomerVisitView(v.Id, v.ServiceName, v.VisitedOn, v.BaseDue, v.ProviderDue,v.VisitedAtUtc,v.BaseDueAtUtc,v.ProviderDueAtUtc)).ToListAsync(ct)));

        customer.MapGet("/recurring", (HttpContext http, int? page, int? size, CancellationToken ct) =>
            Scoped(http, page, size, async (_, account, skip, take) =>
                (await http.RequestServices.GetRequiredService<RecurringDueQueries>().ForCustomer(account, skip, take, ct))
                    .Select(ToCustomerRecurring).ToList()));

        provider.MapGet("/businesses/{businessId:guid}/recurring", (Guid businessId, HttpContext http, int? page, int? size, CancellationToken ct) =>
            BusinessScoped(http, businessId, false, page, size, ct, async (_, account, skip, take) =>
                await http.RequestServices.GetRequiredService<RecurringDueQueries>().ForProvider(account, businessId, skip, take, ct)));

        customer.MapGet("/businesses/{businessId:guid}/recurring", (Guid businessId, HttpContext http, int? page, int? size, CancellationToken ct) =>
            BusinessScoped(http, businessId, true, page, size, ct, async (_, account, skip, take) =>
                (await http.RequestServices.GetRequiredService<RecurringDueQueries>().ForCustomer(account, businessId, skip, take, ct))
                    .Select(ToCustomerRecurring).ToList()));

        provider.MapGet("/businesses/{businessId:guid}/bookings", (Guid businessId, HttpContext http, int? page, int? size, CancellationToken ct) =>
            BusinessScoped(http, businessId, false, page, size, ct, async (scope, account, skip, take) =>
                await (from v in scope.ProviderBookings(account, businessId)
                    join s in scope.ProviderServices(account,businessId) on v.BusinessServiceId equals s.Id
                    join r in scope.ProviderCustomers(account,businessId) on v.CustomerRelationshipId equals r.Id
                    orderby v.Date descending, v.Id
                    select new ProviderBookingView(v.Id, v.CustomerRelationshipId, v.BusinessServiceId, s.Name, r.DisplayName, v.Date, v.Start, v.End, v.Status)).Skip(skip).Take(take).ToListAsync(ct)));

        customer.MapGet("/businesses/{businessId:guid}/bookings", (Guid businessId, HttpContext http, int? page, int? size, CancellationToken ct) =>
            BusinessScoped(http, businessId, true, page, size, ct, async (scope, account, skip, take) =>
                await (from v in scope.CustomerBookings(account, businessId)
                    join s in scope.CustomerServices(account,businessId) on v.BusinessServiceId equals s.Id
                    orderby v.Date descending, v.Id
                    select new CustomerBookingView(v.Id, v.BusinessServiceId, s.Name, v.Date, v.Start, v.End, v.Status)).Skip(skip).Take(take).ToListAsync(ct)));
    }

    private static async Task<IResult> Scoped<T>(HttpContext http, int? page, int? size,
        Func<TenantScope, Guid, int, int, Task<List<T>>> read)
    {
        if (!Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier), out var account)) return Results.Unauthorized();
        var scope = http.RequestServices.GetService<TenantScope>();
        if (scope is null) return Results.StatusCode(503);
        var number = page ?? 1; var limit = size ?? 50;
        if (number is < 1 or > 10000 || limit is < 1 or > 100) return Results.BadRequest();
        return Results.Ok(await read(scope, account, (number - 1) * limit, limit));
    }

    private static async Task<IResult> BusinessScoped<T>(HttpContext http, Guid businessId, bool customer, int? page, int? size,
        CancellationToken ct, Func<TenantScope, Guid, int, int, Task<List<T>>> read)
    {
        if (!Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier), out var account)) return Results.Unauthorized();
        var scope = http.RequestServices.GetService<TenantScope>();
        if (scope is null) return Results.StatusCode(503);
        var visible = customer ? scope.CustomerBusinesses(account) : scope.OwnedBusinesses(account);
        if (!await visible.AnyAsync(b => b.Id == businessId, ct)) return Results.NotFound();
        return await Scoped(http, page, size, read);
    }

    private sealed record SavedInput(bool? Saved);
    private sealed record BusinessView(Guid Id, string Name, Guid? CategoryId, string Province, string City, string Address, int BookingCapacity, string? CategoryName,bool IsSaved,bool HasPhoto,Guid? MainCategoryId,string? MainCategoryName,bool IsMuted,double? Latitude,double? Longitude);
    private sealed record CustomerView(Guid Id, string DisplayName, string Mobile);
    private sealed record ProviderVisitView(Guid Id, Guid CustomerRelationshipId, string ServiceName, DateOnly VisitedOn, DateOnly ProviderDue, string Note);
    private sealed record CustomerVisitView(Guid Id, string ServiceName, DateOnly VisitedOn, DateOnly BaseDue, DateOnly ProviderDue,DateTimeOffset? VisitedAtUtc,DateTimeOffset? BaseDueAtUtc,DateTimeOffset? ProviderDueAtUtc);
    private sealed record ProviderBookingView(Guid Id, Guid CustomerRelationshipId, Guid BusinessServiceId, string ServiceName, string CustomerName, DateOnly Date, TimeOnly Start, TimeOnly End, string Status);
    private static CustomerRecurringView ToCustomerRecurring(RecurringObligation r) =>
        new(r.BusinessId, r.VisitId, r.ServiceId, r.ServiceName, r.VisitedOn, r.BaseDue, r.ProviderDue, r.SuggestedDue,
            r.EffectiveDue, r.RemindersEnabled, r.LeadDays, r.Weekdays, r.CustomerOverride,r.RecurrenceUnit,r.RecurrenceCount,r.VisitedAtUtc,r.BaseDueAtUtc,r.ProviderDueAtUtc,r.SuggestedDueAtUtc,r.EffectiveDueAtUtc);
    private sealed record CustomerRecurringView(Guid BusinessId, Guid VisitId, Guid ServiceId, string ServiceName, DateOnly VisitedOn, DateOnly BaseDue, DateOnly ProviderDue, DateOnly SuggestedDue, DateOnly EffectiveDue, bool RemindersEnabled, int? LeadDays, int Weekdays, DateOnly? CustomerOverride,string? RecurrenceUnit,int? RecurrenceCount,DateTimeOffset? VisitedAtUtc,DateTimeOffset? BaseDueAtUtc,DateTimeOffset? ProviderDueAtUtc,DateTimeOffset? SuggestedDueAtUtc,DateTimeOffset? EffectiveDueAtUtc);
    private sealed record CustomerBookingView(Guid Id, Guid BusinessServiceId, string ServiceName, DateOnly Date, TimeOnly Start, TimeOnly End, string Status);
}
