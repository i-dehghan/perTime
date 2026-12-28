namespace PerTime.Operations;

public static class BookingCapacity
{
    // Half-open intervals: a booking ending at 10:00 does not conflict with one starting at 10:00.
    // Count simultaneous usage rather than every intersecting row across a long candidate.
    public static int Peak(IEnumerable<(TimeOnly Start, TimeOnly End)> intervals)
    {
        var count = 0; var peak = 0;
        foreach (var point in intervals.SelectMany(i => new[] { (Time: i.Start, Delta: 1), (Time: i.End, Delta: -1) })
                     .OrderBy(p => p.Time).ThenBy(p => p.Delta))
        {
            count += point.Delta; peak = Math.Max(peak, count);
        }
        return peak;
    }
}
