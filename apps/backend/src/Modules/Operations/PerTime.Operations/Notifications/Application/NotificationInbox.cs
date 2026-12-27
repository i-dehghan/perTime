namespace PerTime.Operations;

public sealed record NotificationView(Guid Id, string Kind, string Message, DateTimeOffset CreatedUtc, DateTimeOffset? ReadUtc);

/// <summary>Recipient-scoped inbox. The adapter materializes eligible pending membership
/// invitations and handles idempotent mark-read; it never exposes another recipient's notices.</summary>
public interface INotificationInbox
{
    Task<List<NotificationView>> ReadAsync(Guid account,bool customer,int skip,int take,CancellationToken ct);
    Task<bool> MarkReadAsync(Guid account,bool customer,Guid id,CancellationToken ct);
}
