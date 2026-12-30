namespace PerTime.Operations;

public sealed class CustomerRelationship
{
    public static bool ValidDecision(string? decision)=>decision is "granted" or "rejected" or "revoked";
    public static bool ValidCanonicalMobile(string? mobile)=>mobile is {Length:13}&&mobile.StartsWith("+989",StringComparison.Ordinal)&&mobile.AsSpan(1).ToString().All(char.IsAsciiDigit);
    public static CustomerRelationship Request(Guid id,Guid business,string mobile,DateTimeOffset now)
    {
        if(!ValidCanonicalMobile(mobile))throw new ArgumentException("Canonical mobile required.",nameof(mobile));
        return new(){Id=id,BusinessId=business,Mobile=mobile,ConsentState="pending",CreatedUtc=now};
    }
    public static CustomerRelationship RequestByCustomer(Guid id,Guid business,Guid customer,string mobile,DateTimeOffset now)
    {
        if(customer==Guid.Empty)throw new ArgumentException("Verified customer required.",nameof(customer));
        var row=Request(id,business,mobile,now);
        row.Direction="customer";row.CustomerAccountId=customer;
        return row;
    }
    public bool CanDecide(Guid customer,string decision)=>ValidDecision(decision)&&
        (Direction=="provider"||decision=="revoked")&&
        (CustomerAccountId is null||CustomerAccountId==customer)&&
        (ConsentState==decision||(decision=="revoked"?ConsentState=="granted":ConsentState=="pending"));
    public bool Decide(Guid customer,string displayName,string decision,DateTimeOffset now)
    {
        if(!CanDecide(customer,decision))return false;
        if(ConsentState==decision)return true;
        ConsentState=decision;
        // Rejection does not bind or reveal a profile; revocation preserves the binding for history.
        if(decision=="granted"){CustomerAccountId=customer;DisplayName=displayName;ConsentedUtc=now;}
        return true;
    }


    public bool DecideByProvider(Guid customer,string displayName,string decision,DateTimeOffset now)
    {
        if(Direction!="customer"||CustomerAccountId!=customer||decision is not ("granted" or "rejected"))
            return false;
        if(ConsentState==decision)return true;
        if(ConsentState!="pending")return false;
        ConsentState=decision;
        if(decision=="granted"){DisplayName=displayName;ConsentedUtc=now;}
        return true;
    }

    public string Direction { get; internal set; } = "provider";
    public Guid Id { get; internal set; }
    public Guid BusinessId { get; internal set; }
    public Guid? CustomerAccountId { get; internal set; }
    public string Mobile { get; internal set; } = "";
    public string DisplayName { get; internal set; } = "";
    public string ConsentState { get; internal set; } = "pending";
    public DateTimeOffset? ConsentedUtc { get; internal set; }
    public DateTimeOffset CreatedUtc { get; internal set; }
}

public sealed class CustomerCheckIn
{
    public static CustomerCheckIn Issue(Guid business,Guid relationship,Guid customer,string digest,DateTimeOffset now)
    {
        if(business==Guid.Empty||relationship==Guid.Empty||customer==Guid.Empty||!RelationshipQrCode.ValidDigest(digest))
            throw new ArgumentException("Scoped check-in digest required.");
        return new(){Id=Guid.NewGuid(),BusinessId=business,CustomerRelationshipId=relationship,CustomerAccountId=customer,
            TokenDigest=digest,IssuedUtc=now,ExpiresUtc=now+RelationshipQrCode.Lifetime};
    }

    public Guid Id { get; internal set; }
    public Guid BusinessId { get; internal set; }
    public Guid CustomerRelationshipId { get; internal set; }
    public Guid CustomerAccountId { get; internal set; }
    public string TokenDigest { get; internal set; } = "";
    public DateTimeOffset IssuedUtc { get; internal set; }
    public DateTimeOffset ExpiresUtc { get; internal set; }
    public DateTimeOffset? RevokedUtc { get; internal set; }
    public DateTimeOffset? RedeemedUtc { get; internal set; }
    public Guid? RedeemedByAccountId { get; internal set; }
}

/// <summary>One-time business-issued membership invitation. Redemption only creates or identifies a pending consent request.</summary>
public sealed class MembershipInvitation
{
    public static MembershipInvitation Issue(Guid business,Guid provider,string digest,DateTimeOffset now)
    {
        if(business==Guid.Empty||provider==Guid.Empty||!RelationshipQrCode.ValidDigest(digest))
            throw new ArgumentException("Scoped invitation digest required.");
        return new(){Id=Guid.NewGuid(),BusinessId=business,ProviderAccountId=provider,
            TokenDigest=digest,IssuedUtc=now,ExpiresUtc=now+RelationshipQrCode.Lifetime};
    }

    public Guid Id { get; internal set; }
    public Guid BusinessId { get; internal set; }
    public Guid ProviderAccountId { get; internal set; }
    public string TokenDigest { get; internal set; } = "";
    public DateTimeOffset IssuedUtc { get; internal set; }
    public DateTimeOffset ExpiresUtc { get; internal set; }
    public DateTimeOffset? RevokedUtc { get; internal set; }
    public DateTimeOffset? RedeemedUtc { get; internal set; }
    public Guid? RedeemedByAccountId { get; internal set; }
    public Guid? RedeemedRelationshipId { get; internal set; }
}

public sealed class ConsentEvent
{
    public Guid Id { get; internal set; }
    public Guid BusinessId { get; internal set; }
    public Guid CustomerRelationshipId { get; internal set; }
    public Guid ActorAccountId { get; internal set; }
    public string State { get; internal set; } = "";
    public DateTimeOffset CreatedUtc { get; internal set; }
}
