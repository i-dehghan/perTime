namespace PerTime.Operations;

public sealed class SubscriptionPlan
{
    public bool Revise(string? name,int duration,long price,bool active,DateTimeOffset now)
    {
        name=name?.Trim();
        if(name is not {Length:>0 and <=120}||name.Any(char.IsControl)||duration is <1 or >3650||price<0)return false;
        Name=name;DurationDays=duration;PriceRial=price;IsActive=active;UpdatedUtc=now;return true;
    }


    public Guid Id { get; internal set; }
    public string Name { get; internal set; } = "";
    public int DurationDays { get; internal set; }
    public long PriceRial { get; internal set; }
    public bool IsActive { get; internal set; } = true;
    public DateTimeOffset CreatedUtc { get; internal set; }
    public DateTimeOffset UpdatedUtc { get; internal set; }
}

/// <summary>Server-recorded intent and immutable purchased plan/price snapshot.
/// Only a trusted gateway verification can settle this record.</summary>
public sealed class PaymentIntent
{
    public bool MatchesVerification(string gateway,string authority,long amount,string currency,string? reference)=>
        State=="bound"&&Gateway==gateway&&Authority==authority&&AmountRial==amount&&currency=="IRR"&&
        reference is {Length:>0 and <=200}&&!reference.Any(char.IsControl)&&reference==reference.Trim();
    public bool Bind(string authority)
    {
        if(Authority is not null)return Authority==authority;
        if(State!="created"||authority is not {Length:>0 and <=200}||authority.Any(char.IsControl)||authority!=authority.Trim())return false;
        Authority=authority;State="bound";return true;
    }
    public bool Settle(string gateway,string authority,long amount,string currency,string reference,DateTimeOffset now)
    {
        if(State=="settled")return VerifiedReference==reference&&Gateway==gateway&&Authority==authority&&AmountRial==amount&&currency=="IRR";
        if(!MatchesVerification(gateway,authority,amount,currency,reference))return false;
        State="settled";VerifiedReference=reference;SettledUtc=now;return true;
    }
    public bool Fail(DateTimeOffset now)
    {
        if(State=="failed")return true;
        if(State!="bound")return false;
        State="failed";FailedUtc=now;return true;
    }


    public Guid Id { get; internal set; }
    public Guid BusinessId { get; internal set; }
    public Guid OwnerAccountId { get; internal set; }
    public Guid RequestId { get; internal set; }
    public string Purpose { get; internal set; } = "";
    public string Gateway { get; internal set; } = "";
    public string? Authority { get; internal set; }
    public string? VerifiedReference { get; internal set; }
    public long AmountRial { get; internal set; }
    public Guid? PlanId { get; internal set; }
    public string? PlanName { get; internal set; }
    public int? DurationDays { get; internal set; }
    public string State { get; internal set; } = "created";
    public DateTimeOffset CreatedUtc { get; internal set; }
    public DateTimeOffset? SettledUtc { get; internal set; }
    public DateTimeOffset? FailedUtc { get; internal set; }
}

/// <summary>Isolated sandbox provider receipt. No real merchant or bank account.</summary>
public sealed class SandboxGatewayTransaction
{
    public bool Decide(PaymentIntent intent,string decision,DateTimeOffset now)
    {
        if(decision is not ("paid" or "failed")||intent.Id!=PaymentIntentId||
           intent.Authority!=Authority||intent.AmountRial!=AmountRial)return false;
        if(State!="pending")return State==decision;
        if(intent.State!="bound")return false;
        if(decision=="failed"&&!intent.Fail(now))return false;
        State=decision;DecidedUtc=now;
        if(decision=="paid")Reference="test-ref-"+PaymentIntentId.ToString("N");
        return true;
    }


    public Guid PaymentIntentId { get; internal set; }
    public string Authority { get; internal set; } = "";
    public string? Reference { get; internal set; }
    public long AmountRial { get; internal set; }
    public string State { get; internal set; } = "pending";
    public DateTimeOffset CreatedUtc { get; internal set; }
    public DateTimeOffset? DecidedUtc { get; internal set; }
}

public sealed class BusinessSubscription
{
    // Plan snapshot is immutable once granted; the caller must first lock the business.
    public static BusinessSubscription? Record(Guid business,Guid actor,Guid request,Guid plan,
        string name,int days,long price,DateTimeOffset now,DateTimeOffset? currentEnd,Guid? verifiedIntent=null)
    {
        var starts=currentEnd??now;
        if(days is <1 or >3650||price<0||starts.Year>9989||name is null||
           verifiedIntent.HasValue&&(verifiedIntent!=request||price<=0))return null;
        return new(){Id=Guid.NewGuid(),BusinessId=business,PlanId=plan,PlanName=name,DurationDays=days,
            PriceRial=price,StartsUtc=starts,EndsUtc=starts.AddDays(days),GrantedByAccountId=actor,
            RequestId=request,VerifiedPaymentIntentId=verifiedIntent,CreatedUtc=now};
    }


    public Guid Id { get; internal set; }
    public Guid BusinessId { get; internal set; }
    public Guid PlanId { get; internal set; }
    public string PlanName { get; internal set; } = "";
    public int DurationDays { get; internal set; }
    public long PriceRial { get; internal set; }
    public DateTimeOffset StartsUtc { get; internal set; }
    public DateTimeOffset EndsUtc { get; internal set; }
    public Guid GrantedByAccountId { get; internal set; }
    public Guid? VerifiedPaymentIntentId { get; internal set; }
    public Guid RequestId { get; internal set; }
    public DateTimeOffset CreatedUtc { get; internal set; }
}

// This receipt is persisted only by a trusted server-side payment verifier.
// No public endpoint creates or marks a receipt verified.
public sealed class VerifiedWalletPayment
{
    public Guid Id { get; internal set; }
    public Guid BusinessId { get; internal set; }
    public string Gateway { get; internal set; } = "";
    public string Reference { get; internal set; } = "";
    public long AmountRial { get; internal set; }
    public DateTimeOffset VerifiedUtc { get; internal set; }
}

public sealed class SmsWalletEntry
{
    public bool MatchesMovement(string kind,long amount,Guid? receipt) =>
        Kind==kind&&AmountRial==amount&&VerifiedPaymentId==receipt;


    public Guid Id { get; internal set; }
    public Guid BusinessId { get; internal set; }
    public long Sequence { get; internal set; }
    public string Kind { get; internal set; } = "";
    public Guid SourceId { get; internal set; }
    public Guid? VerifiedPaymentId { get; internal set; }
    public long AmountRial { get; internal set; }
    public long BalanceAfterRial { get; internal set; }
    public DateTimeOffset CreatedUtc { get; internal set; }
}

/// <summary>Append-only administrator-approved single-message price revisions.</summary>
public sealed class SmsTariffRevision
{
    public static SmsTariffRevision? Record(Guid actor,long amount,DateTimeOffset now) =>
        amount<=0?null:new(){AmountRial=amount,UpdatedByAccountId=actor,CreatedUtc=now};


    public long Id { get; internal set; }
    public long AmountRial { get; internal set; }
    public Guid UpdatedByAccountId { get; internal set; }
    public DateTimeOffset CreatedUtc { get; internal set; }
}
