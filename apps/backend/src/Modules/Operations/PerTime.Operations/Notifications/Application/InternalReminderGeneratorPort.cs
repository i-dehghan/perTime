namespace PerTime.Operations;

/// <summary>Application boundary for InternalReminderGenerator; inputs are authenticated/scoped and no provider persistence type is exposed.</summary>
public interface IInternalReminderGenerator
{
    Task<int> GenerateAsync(CancellationToken ct);
}
