namespace PerTime.Operations;

public sealed class PlatformSettings
{
    public int Id { get; set; }
    public int DefaultReminderLeadDays { get; set; }
    public Guid UpdatedByAccountId { get; set; }
    public DateTimeOffset UpdatedUtc { get; set; }
}
