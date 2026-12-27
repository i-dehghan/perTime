namespace PerTime.Operations;

public sealed class WorkInterval
{
    public Guid Id { get; set; }
    public Guid BusinessId { get; set; }
    public int Weekday { get; set; }
    public int Ordinal { get; set; }
    public bool IsActive { get; set; } = true;
    public TimeOnly Start { get; set; }
    public TimeOnly End { get; set; }
}

public sealed class Holiday
{
    public bool IsActive { get; set; } = true;
    public Guid BusinessId { get; set; }
    public DateOnly Date { get; set; }
}

public sealed class Booking
{
    public Guid Id { get; set; }
    public Guid BusinessId { get; set; }
    public Guid CustomerRelationshipId { get; set; }
    public Guid BusinessServiceId { get; set; }
    public DateOnly Date { get; set; }
    public TimeOnly Start { get; set; }
    public TimeOnly End { get; set; }
    public string Status { get; set; } = "pending";
    public DateTimeOffset CreatedUtc { get; set; }
}

public sealed class BookingEvent
{
    public Guid Id { get; set; }
    public Guid BookingId { get; set; }
    public Guid ActorAccountId { get; set; }
    public string Action { get; set; } = "";
    public DateOnly Date { get; set; }
    public TimeOnly Start { get; set; }
    public TimeOnly End { get; set; }
    public DateTimeOffset CreatedUtc { get; set; }
}

public sealed class CapacityWatch
{
    public Guid Id { get; set; }
    public Guid BusinessId { get; set; }
    public Guid CustomerRelationshipId { get; set; }
    public Guid CustomerAccountId { get; set; }
    public Guid BusinessServiceId { get; set; }
    public DateOnly Date { get; set; }
    public TimeOnly Start { get; set; }
    public TimeOnly End { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedUtc { get; set; }
    public DateTimeOffset? FulfilledUtc { get; set; }
}
