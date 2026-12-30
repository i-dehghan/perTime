namespace PerTime.Operations;

public sealed record NotificationView(Guid Id, string Kind, string Message, DateTimeOffset CreatedUtc, DateTimeOffset? ReadUtc);

/// <summary>Recipient-scoped inbox. The adapter materializes eligible pending membership
/// invitations and handles idempotent mark-read; it never exposes another recipient's notices.</summary>
public interface INotificationInbox
{
    Task<List<NotificationView>> ReadAsync(Guid account,bool customer,int skip,int take,CancellationToken ct);
    Task<bool> MarkReadAsync(Guid account,bool customer,Guid id,CancellationToken ct);
}

/// <summary>Bounded recipient read operation; transport cannot bypass page limits.
/// The recipient-scoped adapter owns atomic first-read and role authorization.</summary>
public sealed class NotificationInboxUseCases(INotificationInbox inbox)
{
    public Task<List<NotificationView>?> ReadAsync(Guid account,bool customer,int page,int size,CancellationToken ct)=>
        page is <1 or >10000||size is <1 or >100
            ?Task.FromResult<List<NotificationView>?>(null):ReadPageAsync(account,customer,page,size,ct);
    private async Task<List<NotificationView>?> ReadPageAsync(Guid account,bool customer,int page,int size,CancellationToken ct)=>
        await inbox.ReadAsync(account,customer,(page-1)*size,size,ct);
    public Task<bool> MarkReadAsync(Guid account,bool customer,Guid id,CancellationToken ct)=>
        inbox.MarkReadAsync(account,customer,id,ct);
}
