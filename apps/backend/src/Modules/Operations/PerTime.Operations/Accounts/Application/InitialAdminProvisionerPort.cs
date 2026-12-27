namespace PerTime.Operations;

public enum InitialAdminOutcome { Created, AlreadyProvisioned, NotVerifiedAccount, Conflict }

/// <summary>Application boundary for InitialAdminProvisioner; inputs are authenticated/scoped and no provider persistence type is exposed.</summary>
public interface IInitialAdminProvisioner
{
    Task<InitialAdminOutcome> BootstrapAsync(string canonicalMobile,CancellationToken ct);
}
