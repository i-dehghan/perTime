using PerTime.Operations.Bookings.Domain;

namespace PerTime.Operations.Bookings.Application;

public sealed record RecentBookingItem(string Id, string BusinessId, string BusinessName,
    string ServiceName, DateOnly Date, TimeOnly Start, TimeOnly End, string Status);
public sealed record RecentBookingPage(DateOnly From, DateOnly Through, IReadOnlyList<RecentBookingItem> Items, bool HasMore);

/// <summary>Adapter contract: return only the authenticated customer's consent-scoped records,
/// newest first (date, start, id), within the supplied window.</summary>
public interface IRecentBookingReadStore
{
    Task<List<RecentBookingItem>> FindAsync(RecentBookingWindow window, int skip, int take, CancellationToken ct);
}

public sealed class RecentCustomerBookings(IRecentBookingReadStore store, TimeProvider clock)
{
    public const int PageSize = 20;
    public const int LastPage = 10000; // bounded, matches the existing read API page limit
    public async Task<RecentBookingPage> ReadAsync(int page, CancellationToken ct)
    {
        if (page is < 1 or > LastPage) throw new ArgumentOutOfRangeException(nameof(page));
        var window = RecentBookingWindow.At(clock.GetUtcNow());
        var rows = await store.FindAsync(window, (page - 1) * PageSize, PageSize + 1, ct);
        return new(window.From, window.Through, rows.Take(PageSize).ToArray(), rows.Count > PageSize);
    }
}

/// <summary>Bind the read adapter to the authenticated actor, never to an account field from the request.</summary>
public interface IRecentBookingReadStoreFactory
{
    IRecentBookingReadStore ForCustomer(Guid account);
}

public sealed class RecentCustomerBookingQuery(IRecentBookingReadStoreFactory stores,TimeProvider clock)
{
    public Task<RecentBookingPage> ReadAsync(Guid authenticatedAccount,int page,CancellationToken ct) =>
        new RecentCustomerBookings(stores.ForCustomer(authenticatedAccount),clock).ReadAsync(page,ct);
}
