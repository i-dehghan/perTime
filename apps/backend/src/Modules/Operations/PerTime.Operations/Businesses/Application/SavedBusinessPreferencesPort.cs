namespace PerTime.Operations;

/// <summary>Application boundary for SavedBusinessPreferences; inputs are authenticated/scoped and no provider persistence type is exposed.</summary>
public interface ISavedBusinessPreferences
{
    Task<bool> SetAsync(Guid account,Guid business,bool saved,CancellationToken ct);
}
