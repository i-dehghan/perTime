namespace PerTime.Operations.Bookings.Domain;

/// <summary>Seven local calendar dates including today, independent of server timezone.</summary>
public readonly record struct RecentBookingWindow(DateOnly From, DateOnly Through)
{
    private static readonly TimeZoneInfo Tehran = TimeZoneInfo.FindSystemTimeZoneById("Asia/Tehran");
    public static RecentBookingWindow At(DateTimeOffset utc)
    {
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(utc, Tehran).DateTime);
        return new(today.AddDays(-6), today);
    }
    public bool Contains(DateOnly date) => date >= From && date <= Through;
}
