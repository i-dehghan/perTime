using System.Globalization;

namespace PerTime.Operations;

public sealed record AvailableBookingInterval(string Start, string End);

public static class BookingAvailability
{
    public const int DefaultSlotMinutes = BookingDuration.DefaultMinutes;
    public static bool ValidDuration(int minutes) => BookingDuration.IsValid(minutes);
    // Slot step controls allowed start times; duration controls occupancy. Existing services
    // without an override retain the historical equal step and duration behavior.
    public static bool IsSlot(TimeOnly opening, TimeOnly closing, TimeOnly start, TimeOnly end, int minutes, int? durationMinutes = null) =>
        ValidDuration(minutes) && ValidDuration(durationMinutes ?? minutes) && start >= opening && start < end && end <= closing &&
        (end - start).TotalMinutes == (durationMinutes ?? minutes) && (start - opening).Ticks % TimeSpan.FromMinutes(minutes).Ticks == 0;

    // Slots are anchored to the opening of each shift, never to the edge of a busy booking.
    public static IReadOnlyList<AvailableBookingInterval> Slots(
        IEnumerable<(TimeOnly Start, TimeOnly End)> working, IEnumerable<AvailableBookingInterval> free, int minutes, int? durationMinutes = null)
    {
        var duration = durationMinutes ?? minutes;
        if (!ValidDuration(minutes) || !ValidDuration(duration)) return [];
        var ranges = free.ToArray();
        var result = new List<AvailableBookingInterval>();
        foreach (var (opening, closing) in working.OrderBy(i => i.Start))
            for (var start = opening.ToTimeSpan(); start + TimeSpan.FromMinutes(duration) <= closing.ToTimeSpan(); start += TimeSpan.FromMinutes(minutes))
            {
                var from = TimeOnly.FromTimeSpan(start).ToString("HH:mm", CultureInfo.InvariantCulture);
                var until = TimeOnly.FromTimeSpan(start + TimeSpan.FromMinutes(duration)).ToString("HH:mm", CultureInfo.InvariantCulture);
                if (ranges.Any(r => string.CompareOrdinal(r.Start, from) <= 0 && string.CompareOrdinal(r.End, until) >= 0))
                    result.Add(new(from, until));
            }
        return result;
    }

    // Available ranges contain no customer details. Any overlap with an appointment of the
    // requesting account blocks the range, independently of the business' parallel capacity.
    // Retain individual working-interval boundaries, including adjacent shifts.
    public static IReadOnlyList<AvailableBookingInterval> FreeIntervals(
        IEnumerable<(TimeOnly Start, TimeOnly End)> working,
        IEnumerable<(TimeOnly Start, TimeOnly End)> booked,
        IEnumerable<(TimeOnly Start, TimeOnly End)> own,
        int capacity, int earliestMinute = 0)
    {
        if (capacity < 1 || earliestMinute >= 1440) return [];
        var limit = TimeOnly.MinValue.AddMinutes(Math.Max(0, earliestMinute));
        var events = booked.SelectMany(i=>Events(i.Start,i.End,1))
            .Concat(own.SelectMany(i=>Events(i.Start,i.End,capacity)))
            .GroupBy(e=>e.Time).ToDictionary(g=>g.Key,g=>g.Sum(e=>e.Delta));
        var result = new List<AvailableBookingInterval>();
        foreach(var (opening, closing) in working.OrderBy(i=>i.Start))
        {
            var start=opening<limit?limit:opening;
            if(start>=closing)continue;
            var count=events.Where(e=>e.Key<=start).Sum(e=>e.Value);
            TimeOnly? free=count<capacity?start:null;
            foreach(var point in events.Where(e=>e.Key>start&&e.Key<closing).OrderBy(e=>e.Key))
            {
                count+=point.Value;
                if(count>=capacity&&free is TimeOnly from){Add(from,point.Key);free=null;}
                else if(count<capacity&&free is null)free=point.Key;
            }
            if(free is TimeOnly last)Add(last,closing);
        }
        return result;

        static IEnumerable<(TimeOnly Time,int Delta)> Events(TimeOnly start,TimeOnly end,int weight)
        {
            if(start>=end)yield break;
            yield return(start,weight);yield return(end,-weight);
        }
        void Add(TimeOnly from,TimeOnly until)
        {
            // The UI requests whole minutes; never round into a busy period.
            var start=(int)Math.Ceiling(from.ToTimeSpan().TotalMinutes);
            var end=(int)Math.Floor(until.ToTimeSpan().TotalMinutes);
            if(start>=end)return;
            result.Add(new(TimeOnly.MinValue.AddMinutes(start).ToString("HH:mm",CultureInfo.InvariantCulture),
                TimeOnly.MinValue.AddMinutes(end).ToString("HH:mm",CultureInfo.InvariantCulture)));
        }
    }
}
