namespace PerTime.Operations;

public sealed record AccountProfileView(string DisplayName,string MaskedMobile);
public interface IAccountDirectory
{
    Task<AccountProfileView?> ProfileAsync(Guid account,CancellationToken ct);
    Task<Guid?> FindVerifiedMobileAsync(string canonicalMobile,CancellationToken ct);
}

/// <summary>Account/session orchestration after the identity boundary has verified mobile
/// possession or the explicitly configured isolated operator credential. Live sign-in never
/// adds an account or grants a requested role. The session adapter independently verifies roles.</summary>
public sealed class VerifiedAccountAccess(IAccountDirectory directory,ICustomerAccounts accounts,IAccountSessions sessions)
{
    public static readonly TimeSpan SessionLifetime=TimeSpan.FromHours(24);

    public async Task<IssuedSession?> SignInAsync(string canonicalMobile,string role,bool isolatedSelfService,CancellationToken ct)
    {
        if(role is not ("customer" or "provider" or "admin"))return null;
        Guid? id;
        if(isolatedSelfService)
        {
            if(role=="admin")return null;
            const string testName="کاربر پرتایم";
            id=role=="provider" ? await accounts.RegisterProviderVerifiedAsync(canonicalMobile,testName,ct)
                : await accounts.RegisterVerifiedAsync(canonicalMobile,testName,ct);
        }
        else id=await directory.FindVerifiedMobileAsync(canonicalMobile,ct);
        return id is Guid account ? await sessions.IssueAsync(account,role,SessionLifetime,ct) : null;
    }

    public async Task<IssuedSession?> RegisterAsync(string canonicalMobile,string displayName,bool provider,CancellationToken ct)
    {
        var account=provider ? await accounts.RegisterProviderVerifiedAsync(canonicalMobile,displayName,ct)
            : await accounts.RegisterVerifiedAsync(canonicalMobile,displayName,ct);
        return await sessions.IssueAsync(account,provider?"provider":"customer",SessionLifetime,ct);
    }
}
