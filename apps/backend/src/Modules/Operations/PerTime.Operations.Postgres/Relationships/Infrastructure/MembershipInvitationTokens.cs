using Microsoft.EntityFrameworkCore;
using PerTime.Operations;

namespace PerTime.Operations.Postgres;

public sealed class MembershipInvitationTokens(OperationsDbContext db,TenantScope tenant,TimeProvider clock) : IMembershipInvitationTokens
{
    public async Task<MembershipInviteGrant?> IssueAsync(Guid provider,Guid business,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        if(!await LockBusiness(business,ct)||!await tenant.OwnedBusinesses(provider).AnyAsync(b=>b.Id==business,ct))return null;
        var now=clock.GetUtcNow();var expires=now.AddMinutes(2);
        // Renewing invalidates an outstanding invitation for the same business.
        await db.MembershipInvitations.Where(r=>r.BusinessId==business&&r.RedeemedUtc==null&&r.RevokedUtc==null&&r.ExpiresUtc>now)
            .ExecuteUpdateAsync(set=>set.SetProperty(r=>r.RevokedUtc,now),ct);
        var code=MembershipInviteCode.Create();
        db.MembershipInvitations.Add(new MembershipInvitation{Id=Guid.NewGuid(),BusinessId=business,ProviderAccountId=provider,
            TokenDigest=MembershipInviteCode.Digest(code),IssuedUtc=now,ExpiresUtc=expires});
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new(code,expires);
    }

    /// <summary>Consumption creates only a pending request, with mobile resolved from the verified actor.</summary>
    public async Task<ConsentResult> RedeemAsync(Guid customer,string? code,CancellationToken ct)
    {
        if(!MembershipInviteCode.Valid(code))return new(ConsentOutcome.NotFound);
        var hash=MembershipInviteCode.Digest(code!);var now=clock.GetUtcNow();
        var candidate=await db.MembershipInvitations.AsNoTracking().Where(r=>r.TokenDigest==hash&&r.RevokedUtc==null&&r.RedeemedUtc==null&&r.ExpiresUtc>now)
            .Select(r=>new{r.Id,r.BusinessId,r.ProviderAccountId}).SingleOrDefaultAsync(ct);
        if(candidate is null)return new(ConsentOutcome.NotFound);
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        // Same lock order as mobile invitations: business, then relationship.
        // This serializes QR rotation, concurrent scans and ordinary mobile requests.
        if(!await LockBusiness(candidate.BusinessId,ct)||!await tenant.OwnedBusinesses(candidate.ProviderAccountId).AnyAsync(b=>b.Id==candidate.BusinessId,ct))
            return new(ConsentOutcome.NotFound);
        now=clock.GetUtcNow();
        if(!await db.MembershipInvitations.AnyAsync(r=>r.Id==candidate.Id&&r.RedeemedUtc==null&&r.RevokedUtc==null&&r.ExpiresUtc>now,ct))
            return new(ConsentOutcome.NotFound);
        var account=await db.Accounts.AsNoTracking().Where(a=>a.Id==customer&&db.AccountRoles.Any(r=>r.AccountId==a.Id&&r.Role=="customer")).SingleOrDefaultAsync(ct);
        if(account is null)return new(ConsentOutcome.NotFound);
        var rows=await db.CustomerRelationships.FromSql($"""
            SELECT * FROM pertime.customer_relationships WHERE "BusinessId"={candidate.BusinessId} AND "Mobile"={account.Mobile} FOR UPDATE
            """).ToListAsync(ct);
        var relationship=rows.SingleOrDefault();
        if(relationship is not null&&(relationship.ConsentState!="pending"||relationship.CustomerAccountId is Guid existing&&existing!=customer))
            return new(ConsentOutcome.Conflict);
        var created=relationship is null;
        if(relationship is null)
        {
            relationship=new CustomerRelationship{Id=Guid.NewGuid(),BusinessId=candidate.BusinessId,Mobile=account.Mobile,
                DisplayName="",ConsentState="pending",CreatedUtc=now};
            db.CustomerRelationships.Add(relationship);
            db.ConsentEvents.Add(new ConsentEvent{Id=Guid.NewGuid(),BusinessId=candidate.BusinessId,
                CustomerRelationshipId=relationship.Id,ActorAccountId=candidate.ProviderAccountId,State="pending",CreatedUtc=now});
            var name=await db.Businesses.AsNoTracking().Where(b=>b.Id==candidate.BusinessId).Select(b=>b.Name).SingleAsync(ct);
            db.Notifications.Add(new Notification{Id=Guid.NewGuid(),RecipientAccountId=customer,BusinessId=candidate.BusinessId,
                SourceKey=$"relationship:{relationship.Id:D}:invite",Kind="relationship_invite",
                Message=$"درخواست عضویت در {name} ثبت شد؛ تأیید شما لازم است.",CreatedUtc=now});
            await db.SaveChangesAsync(ct);
        }
        now=clock.GetUtcNow();
        var changed=await db.MembershipInvitations.Where(r=>r.Id==candidate.Id&&r.TokenDigest==hash&&r.RevokedUtc==null&&r.RedeemedUtc==null&&r.ExpiresUtc>now)
            .ExecuteUpdateAsync(set=>set.SetProperty(r=>r.RedeemedUtc,now).SetProperty(r=>r.RedeemedByAccountId,customer)
                .SetProperty(r=>r.RedeemedRelationshipId,relationship.Id),ct);
        if(changed!=1)return new(ConsentOutcome.NotFound);
        await tx.CommitAsync(ct);return new(ConsentOutcome.Saved,relationship.Id,created?new(customer,candidate.ProviderAccountId):null);
    }

    private async Task<bool> LockBusiness(Guid id,CancellationToken ct)=>
        (await db.Businesses.FromSql($"SELECT * FROM pertime.businesses WHERE \"Id\"={id} FOR UPDATE").AsNoTracking().ToListAsync(ct)).Count==1;
}
