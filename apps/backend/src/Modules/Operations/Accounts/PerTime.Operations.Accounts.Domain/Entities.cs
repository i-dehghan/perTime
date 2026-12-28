namespace PerTime.Operations;

public sealed class Account
{
    public static Account Register(Guid id,string canonicalMobile,string displayName,DateTimeOffset now)
    {
        if(canonicalMobile is not {Length:13}||!canonicalMobile.StartsWith("+989",StringComparison.Ordinal)||!canonicalMobile.AsSpan(1).ToString().All(char.IsAsciiDigit))
            throw new ArgumentException("Canonical mobile required.",nameof(canonicalMobile));
        displayName=displayName.Trim();
        if(displayName.Length is <1 or >120||displayName.Any(char.IsControl))throw new ArgumentException("Invalid display name.",nameof(displayName));
        return new(){Id=id,Mobile=canonicalMobile,DisplayName=displayName,CreatedUtc=now};
    }


    public Guid Id { get; internal set; }
    public string Mobile { get; internal set; } = "";
    public string DisplayName { get; internal set; } = "";
    public DateTimeOffset CreatedUtc { get; internal set; }
}

public sealed class AccountRole
{
    public Guid AccountId { get; internal set; }
    public string Role { get; internal set; } = "";
}

/// <summary>Singleton audit for explicit one-time operator provisioning of the initial administrator.</summary>
public sealed class InitialAdminAudit
{
    public int Id { get; internal set; }
    public Guid AccountId { get; internal set; }
    public DateTimeOffset CreatedUtc { get; internal set; }
}

public sealed class AccountSession
{
    public static AccountSession Issue(Guid id,Guid account,string role,string digest,DateTimeOffset now,TimeSpan lifetime)
    {
        if(lifetime<=TimeSpan.Zero)throw new ArgumentOutOfRangeException(nameof(lifetime));
        return new(){Id=id,AccountId=account,Role=role,TokenDigest=digest,IssuedUtc=now,ExpiresUtc=now+lifetime};
    }


    public Guid Id { get; internal set; }
    public Guid AccountId { get; internal set; }
    public string Role { get; internal set; } = "";
    public string TokenDigest { get; internal set; } = "";
    public DateTimeOffset IssuedUtc { get; internal set; }
    public DateTimeOffset ExpiresUtc { get; internal set; }
    public DateTimeOffset? RevokedUtc { get; internal set; }
}
