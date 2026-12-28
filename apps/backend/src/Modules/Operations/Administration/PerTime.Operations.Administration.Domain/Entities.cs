namespace PerTime.Operations;

public sealed class PlatformSettings
{
    public static PlatformSettings? NewReminderDefault(Guid admin,int days,DateTimeOffset now)=>days is <1 or >30?null:
        new(){Id=1,DefaultReminderLeadDays=days,UpdatedByAccountId=admin,UpdatedUtc=now};


    public int Id { get; internal set; }
    public int DefaultReminderLeadDays { get; internal set; }
    public Guid UpdatedByAccountId { get; internal set; }
    public DateTimeOffset UpdatedUtc { get; internal set; }
}
