using PerTime.Operations;

internal static class ContextAggregateChecks
{
    public static async Task RunAsync()
    {
        var now=new DateTimeOffset(2026,1,1,10,0,0,TimeSpan.Zero);
        var actor=Guid.NewGuid();var business=Guid.NewGuid();var other=Guid.NewGuid();
        var account=Account.Register(actor,"+989000009999","  Synthetic  ",now);
        Check(account.DisplayName=="Synthetic"&&account.Mobile=="+989000009999","Accounts canonical profile");
        Throws(()=>Account.Register(actor,"invalid","Synthetic",now),"Invalid canonical account");
        Check(PlatformSettings.NewReminderDefault(actor,0,now) is null&&PlatformSettings.NewReminderDefault(actor,30,now)?.DefaultReminderLeadDays==30,"Administration reminder bounds");

        var date=DateOnly.FromDateTime(now.DateTime);
        var booking=Booking.Request(Guid.NewGuid(),business,Guid.NewGuid(),Guid.NewGuid(),date,new(9,0),new(10,0),now);
        Check(booking.ApplyChange(true,"accepted",false)==BookingTransitionOutcome.Conflict&&booking.Status=="pending","Booking capacity confirmation required");
        Check(booking.ApplyChange(true,"accepted",true)==BookingTransitionOutcome.Change&&booking.Status=="accepted","Booking accepted");
        Check(booking.ApplyChange(false,"rescheduled",true,date,new TimeOnly(11,0),new TimeOnly(10,0))==BookingTransitionOutcome.Invalid&&booking.Start==new TimeOnly(9,0),"Invalid slot leaves booking intact");
        Check(booking.ApplyChange(false,"rescheduled",true,date,new TimeOnly(11,0),new TimeOnly(12,0))==BookingTransitionOutcome.Change&&booking.Status=="pending"&&booking.Start==new TimeOnly(11,0),"Valid reschedule resets pending");
        Check(booking.ApplyChange(false,"cancelled",false)==BookingTransitionOutcome.Change&&booking.ApplyChange(false,"cancelled",false)==BookingTransitionOutcome.Unchanged,"Booking idempotent terminal cancellation");
        Throws(()=>Booking.Request(Guid.NewGuid(),business,Guid.NewGuid(),Guid.NewGuid(),date,new(10,0),new(10,0),now),"Invalid booking interval");

        var relationship=CustomerRelationship.Request(Guid.NewGuid(),business,account.Mobile,now);
        Check(!relationship.Decide(actor,"Synthetic","revoked",now)&&relationship.ConsentState=="pending","Cannot revoke pending relationship");
        Check(relationship.Decide(actor,"Synthetic","granted",now)&&relationship.CustomerAccountId==actor&&relationship.ConsentedUtc==now,"Grant binds verified actor");
        Check(!relationship.Decide(other,"Other","revoked",now)&&relationship.ConsentState=="granted","Different account may not revoke");
        Check(relationship.Decide(actor,"Synthetic","revoked",now)&&!relationship.Decide(actor,"Synthetic","granted",now),"Final consent cannot reopen");
        var rejected=CustomerRelationship.Request(Guid.NewGuid(),business,account.Mobile,now);
        Check(rejected.Decide(actor,"Synthetic","rejected",now)&&rejected.CustomerAccountId is null&&rejected.DisplayName=="","Rejection never reveals actor/profile");

        var customerRequest=CustomerRelationship.RequestByCustomer(Guid.NewGuid(),business,actor,account.Mobile,now);
        Check(customerRequest.Direction=="customer"&&customerRequest.CustomerAccountId==actor&&customerRequest.ConsentState=="pending"&&customerRequest.DisplayName=="","Verified customer consent request is private and pending");
        Check(!customerRequest.Decide(actor,"Synthetic","granted",now)&&!customerRequest.Decide(actor,"Synthetic","rejected",now)&&!customerRequest.DecideByProvider(other,"Other","granted",now),"Customer may not approve own request and wrong customer cannot be bound");
        Check(customerRequest.DecideByProvider(actor,"Synthetic","granted",now)&&customerRequest.DecideByProvider(actor,"Synthetic","granted",now)&&customerRequest.ConsentedUtc==now,"Provider approval grants consent once");
        Check(customerRequest.Decide(actor,"Synthetic","revoked",now)&&!customerRequest.DecideByProvider(actor,"Synthetic","granted",now),"Revocation prevents reopening");
        var customerReject=CustomerRelationship.RequestByCustomer(Guid.NewGuid(),business,actor,account.Mobile,now);
        Check(customerReject.DecideByProvider(actor,"Synthetic","rejected",now)&&customerReject.DisplayName==""&&!customerReject.DecideByProvider(actor,"Synthetic","granted",now),"Provider rejection keeps private display and remains final");
        var ticket=SupportTicket.Open(Guid.NewGuid(),actor,"customer",null,Guid.NewGuid()," question ",now);
        Check(ticket.Subject=="question"&&ticket.Reply(Guid.NewGuid(),actor,"customer",Guid.NewGuid()," text ",now)?.Body=="text","Ticket opens with canonical message");
        Check(ticket.Reply(Guid.NewGuid(),other,"admin",Guid.NewGuid(),"reply",now)!=null&&ticket.Status=="in_progress","Admin reply progresses ticket");
        Check(!ticket.ChangeStatus("customer","resolved",now)&&ticket.ChangeStatus("admin","resolved",now)&&ticket.Reply(Guid.NewGuid(),actor,"customer",Guid.NewGuid(),"late",now)==null,"Ticket role and terminal state");
        Check(ticket.ChangeStatus("customer","closed",now)&&!ticket.ChangeStatus("admin","open",now),"Closed ticket cannot reopen");

        var profile=new Business{Id=business,OwnerAccountId=actor};
        Check(!profile.UpdateProfile("A","B","N","P","C","Address",91,0)&&profile.Name=="","Invalid location no mutation");
        Check(profile.UpdateProfile("A","B"," N ","P","C","Address",35.1,51.1)&&profile.Name=="N","Business canonical profile");
        var category=new ServiceCategory{Id=Guid.NewGuid()};
        Check(!category.Revise("name",category.Id,10,true)&&category.Name=="","Catalog self-parent denied");
        Check(category.Revise(" name ",null,10,true)&&category.Name=="name","Category revision");
        var service=new BusinessService{IntervalDays=1,RecurrenceUnit=ServiceRecurrence.Month};
        Check(!service.Revise("service",2,null)&&service.IntervalDays==1,"Recurrence unit never silently reinterpreted");
        Check(service.Revise("service",2,ServiceRecurrence.Month,120)&&service.DurationMinutes==120,"Service explicit recurrence and duration");
        Check(!service.Revise("service",2,ServiceRecurrence.Month,241)&&service.DurationMinutes==120,"Invalid appointment length no mutation");

        var visit=new ServiceVisit();var rec=ServiceRecurrence.Create(2,ServiceRecurrence.Day)!;
        Check(!visit.Revise(date.AddDays(1),null,null,"future",rec,now),"Future visit denied");
        Check(visit.Revise(date,null,date.AddDays(3)," note ",rec,now)&&visit.BaseDue==date.AddDays(2)&&visit.ProviderDue==date.AddDays(3)&&visit.Note=="note","Visit preserves baseline alongside provider override");

        var plan=new SubscriptionPlan();
        Check(!plan.Revise("bad",1,-1,true,now)&&plan.PriceRial==0,"Invalid subscription price no mutation");
        Check(plan.Revise(" plan ",30,5000,true,now)&&plan.Name=="plan","Commercial plan revision");
        var payment=new PaymentIntent{Gateway="fixture",AmountRial=5000};
        Check(payment.Bind("a1")&&!payment.Bind("a2"),"Payment authority immutable");
        Check(!payment.Settle("fixture","a1",5001,"IRR","ref",now)&&payment.State=="bound","Amount mismatch not settled");
        Check(!payment.Settle("fixture","a1",5000,"USD","ref",now),"Currency mismatch not settled");
        Check(payment.Settle("fixture","a1",5000,"IRR","ref",now)&&!payment.Fail(now),"Verified settled intent cannot be failed");
        Check(payment.Settle("fixture","a1",5000,"IRR","ref",now)&&!payment.Settle("fixture","a1",5000,"IRR","other",now),"Verification reference replay only");
        var failed=new PaymentIntent{Gateway="fixture",AmountRial=5000};Check(failed.Bind("a")&&failed.Fail(now)&&!failed.Settle("fixture","a",5000,"IRR","ref",now),"Failed intent never settles");
        var source=Guid.NewGuid();
        var credit=WalletLedger.Append(business,source,"credit",1000,source,null,0,now);
        Check(credit.Entry is {Sequence:1,BalanceAfterRial:1000}&&credit.Entry.MatchesMovement("credit",1000,source),"Wallet domain produces immutable verified-credit append");
        Check(WalletLedger.Append(business,Guid.NewGuid(),"credit",100,null,credit.Entry,0,now).Outcome==LedgerAppendOutcome.Invalid,"Wallet rejects unverified credit shape");
        Check(WalletLedger.Append(business,Guid.NewGuid(),"debit",501,null,credit.Entry,500,now).Outcome==LedgerAppendOutcome.Insufficient,"Durable holds cannot be spent");
        var debit=WalletLedger.Append(business,Guid.NewGuid(),"debit",500,null,credit.Entry,500,now);
        Check(debit.Entry is {Sequence:2,BalanceAfterRial:500}&&credit.Entry!.BalanceAfterRial==1000,"Append keeps prior ledger entry immutable");
        Check(WalletLedger.Append(other,Guid.NewGuid(),"debit",1,null,credit.Entry,0,now).Outcome==LedgerAppendOutcome.Invalid,"Foreign stream head rejected");
        var huge=Guid.NewGuid();var max=WalletLedger.Append(business,huge,"credit",long.MaxValue,huge,null,0,now);
        var overflow=Guid.NewGuid();Check(WalletLedger.Append(business,overflow,"credit",1,overflow,max.Entry,0,now).Outcome==LedgerAppendOutcome.Invalid,"Overflow does not create ledger entry");
        var request=Guid.NewGuid();var grant=BusinessSubscription.Record(business,actor,request,Guid.NewGuid(),"plan",30,5000,now,now.AddDays(10),request);
        Check(grant is not null&&grant.StartsUtc==now.AddDays(10)&&grant.EndsUtc==now.AddDays(40)&&grant.VerifiedPaymentIntentId==request,"Paid entitlement snapshots verified intent and extends existing expiry");
        Check(BusinessSubscription.Record(business,actor,request,Guid.NewGuid(),"plan",30,0,now,null,request) is null,"Unpaid intent cannot create paid grant");
        Check(SmsTariffRevision.Record(actor,0,now) is null&&SmsTariffRevision.Record(actor,42,now)?.AmountRial==42,"Tariff revision amount invariant");
        var intent=new PaymentIntent{Id=request,Gateway="fixture",AmountRial=5000};intent.Bind("authority");
        var sandbox=new SandboxGatewayTransaction{PaymentIntentId=request,Authority="authority",AmountRial=5000};
        Check(sandbox.Decide(intent,"failed",now)&&intent.State=="failed"&&sandbox.State=="failed"&&sandbox.Decide(intent,"failed",now)&&!sandbox.Decide(intent,"paid",now)&&sandbox.Reference is null,"Sandbox first terminal decision wins and failed intent remains unpaid");

        var interval=WorkInterval.Create(business,1,1,new(9,0),new(10,0));
        Check(!interval.Revise(new(10,0),new(9,0))&&interval.Start==new TimeOnly(9,0),"Interval bounds reject mutation");
        interval.Deactivate();Check(!interval.IsActive&&interval.Revise(new(11,0),new(12,0))&&interval.IsActive,"Schedule interval reactivation uses aggregate");
        var holiday=Holiday.Declare(business,date);holiday.SetObserved(false);Check(!holiday.IsActive,"Holiday preserves identity on deactivation");
        var capacity=CapacityWatch.StartWatching(actor,business,relationship.Id,Guid.NewGuid(),date.AddDays(1),new(9,0),new(10,0),now);
        Check(!capacity.RetireIfIneligible(true,now)&&capacity.IsActive,"Future permitted watch remains active");
        Check(capacity.Fulfill(now)&&!capacity.IsActive&&capacity.FulfilledUtc==now&&!capacity.Fulfill(now.AddMinutes(1))&&capacity.FulfilledUtc==now,"Capacity fulfillment is one-shot and immutable");
        var expired=CapacityWatch.StartWatching(actor,business,relationship.Id,Guid.NewGuid(),date,new(9,0),new(10,0),now.AddDays(-1));
        Check(!expired.Fulfill(now)&&expired.RetireIfIneligible(true,now)&&!expired.IsActive&&expired.FulfilledUtc is null&&!expired.Fulfill(now),"Past Tehran slot retires without fulfillment");
        var stopped=CapacityWatch.StartWatching(actor,business,relationship.Id,Guid.NewGuid(),date.AddDays(1),new(9,0),new(10,0),now);
        stopped.Stop();stopped.Stop();
        Check(!stopped.IsActive&&stopped.FulfilledUtc is null&&!stopped.Fulfill(now),"Stopped watch cannot fulfill");
        var revokedWatch=CapacityWatch.StartWatching(actor,business,relationship.Id,Guid.NewGuid(),date.AddDays(1),new(9,0),new(10,0),now);
        Check(revokedWatch.RetireIfIneligible(false,now)&&!revokedWatch.IsActive,"Revoked relationship permanently retires the watch");
        Throws(()=>CapacityWatch.StartWatching(actor,business,relationship.Id,Guid.NewGuid(),date,new(10,0),new(9,0),now),"Invalid watch interval");

        var checkCode=CheckInCode.Create();var inviteCode=MembershipInviteCode.Create();
        Check(CheckInCode.Valid(checkCode)&&!MembershipInviteCode.Valid(checkCode)&&MembershipInviteCode.Valid(inviteCode)&&!CheckInCode.Valid(inviteCode),"QR purpose is disjoint");
        Check(!CheckInCode.Valid(checkCode+"=")&&!CheckInCode.Valid(null)&&!MembershipInviteCode.Valid(inviteCode[..^1]+"!"),"Malformed QR rejected");
        var checkIn=CustomerCheckIn.Issue(business,relationship.Id,actor,CheckInCode.Digest(checkCode),now);
        var invite=MembershipInvitation.Issue(business,other,MembershipInviteCode.Digest(inviteCode),now);
        Check(checkIn.ExpiresUtc==now.AddMinutes(2)&&invite.ExpiresUtc==now.AddMinutes(2)&&checkIn.TokenDigest.Length==64&&invite.TokenDigest.Length==64&&checkIn.RedeemedUtc is null&&invite.RedeemedUtc is null,"Both QR aggregates retain digest and exact lifetime only");
        Throws(()=>CustomerCheckIn.Issue(business,relationship.Id,actor,checkCode,now),"Raw QR cannot be persisted in place of digest");
        Throws(()=>MembershipInvitation.Issue(business,Guid.Empty,MembershipInviteCode.Digest(inviteCode),now),"An invitation requires provider identity");
        var qrPort=new QrFake();var qr=new RelationshipQrUseCases(qrPort,qrPort);
        Check(await qr.RedeemCheckInAsync(other,business,inviteCode,default) is null&&
            (await qr.RedeemInvitationAsync(actor,checkCode,default)).Outcome==ConsentOutcome.NotFound&&qrPort.Redeems==0,"Cross-purpose QR is rejected before adapter");
        await qr.RedeemCheckInAsync(other,business,checkCode,default);await qr.RedeemInvitationAsync(actor,inviteCode,default);
        Check(qrPort.Redeems==2,"Correct purpose dispatches to authoritative adapter");

        var notice=Notification.Raise(actor,business,"capacity:"+capacity.Id.ToString("N"),"capacity_open","Available",now);
        Check(notice.RecipientAccountId==actor&&notice.ReadUtc is null&&notice.CreatedUtc==now&&notice.SourceKey.EndsWith(capacity.Id.ToString("N")),"Raised notice has immutable durable identity");
        Throws(()=>Notification.Raise(actor,business,"","capacity_open","Available",now),"Notice requires durable source");
        var inboxFake=new InboxFake();var inbox=new NotificationInboxUseCases(inboxFake);
        Check(await inbox.ReadAsync(actor,true,0,50,default) is null&&await inbox.ReadAsync(actor,true,1,101,default) is null&&inboxFake.Reads==0,"Unbounded notification pages never reach persistence");
        Check((await inbox.ReadAsync(actor,true,3,100,default))?.Count==0&&inboxFake.Reads==1&&inboxFake.Skip==200&&inboxFake.Size==100,"Valid page maps exact offset and limit");
        var scheduleFake=new ScheduleFake();var scheduleUseCase=new ScheduleUseCases(scheduleFake);
        var work=new WorkSchedule(Enumerable.Repeat(new ScheduleDay(true,"09:00","10:00",false,"",""),7).ToArray(),[]);
        Check(await scheduleUseCase.SaveAsync(actor,business,work with {SlotMinutes=241},default)==BookingOutcome.Invalid&&scheduleFake.Writes==0,"Invalid slot length does not call persistence");
        Check(await scheduleUseCase.SaveAsync(actor,business,work,default)==BookingOutcome.Saved&&scheduleFake.Writes==1,"Valid schedule sends exact operation to adapter");
        var checkoutFake=new CheckoutFake();var checkout=new SandboxCheckoutUseCases(checkoutFake);
        Check((await checkout.InitiateAsync(actor,business,request,"wallet","-1",null,default)).Outcome==PaymentOutcome.Invalid&&checkoutFake.Writes==0,"Invalid purchase amount rejected before port");
        Check((await checkout.InitiateAsync(actor,business,request,"wallet","5000",null,default)).Outcome==PaymentOutcome.Saved&&checkoutFake.Writes==1,"Valid checkout delegates to gated port");
        Check(await checkout.DecideAsync(actor,request,"unknown",default)==PaymentOutcome.Invalid&&checkoutFake.Writes==1,"Invalid sandbox decision rejected before port");
        Check(await checkout.DecideAsync(actor,request,"paid",default)==PaymentOutcome.Saved&&checkoutFake.Writes==2,"Sandbox use case delegates allowed decision");
        Check(!WalletUseCases.TryTariff("1.0",out _)&&!WalletUseCases.TryTariff("-2",out _)&&WalletUseCases.TryTariff("42",out var tariff)&&tariff==42,"Tariff command validation");
        var sms=new SmsDelivery{State="unknown"};
        Check(!sms.Accept(0,now)&&sms.State=="unknown"&&sms.Accept(123,now,10)&&sms.State=="accepted"&&sms.LastStatusCode==10&&!sms.Accept(124,now),"SMS proof and acknowledgement idempotency");

        var fake=new ConsentFake();var useCase=new ConsentUseCases(fake);
        Check((await useCase.DecideAsync(actor,relationship.Id,"pending",default)).Outcome==ConsentOutcome.Invalid&&fake.Writes==0,"Invalid consent rejected before port");
        Check((await useCase.RequestAsync(actor,business,"invalid",default)).Outcome==ConsentOutcome.Invalid&&fake.Writes==0,"Invalid mobile rejected before port");
        Check((await useCase.DecideAsync(actor,relationship.Id,"granted",default)).Outcome==ConsentOutcome.Saved&&fake.Writes==1&&fake.Actor==actor,"Valid consent delegates exact actor and intent");
        Check((await useCase.RequestByCustomerAsync(actor,Guid.Empty,default)).Outcome==ConsentOutcome.Invalid&&fake.Writes==1,"Invalid discovery target rejected before consent port");
        Check((await useCase.DecideByProviderAsync(other,business,customerRequest.Id,"revoked",default)).Outcome==ConsentOutcome.Invalid&&fake.Writes==1,"Provider cannot revoke customer consent");
        Check((await useCase.RequestByCustomerAsync(actor,business,default)).Outcome==ConsentOutcome.Saved&&fake.Writes==2&&fake.Actor==actor,"Customer request delegates verified actor and business");
        Check((await useCase.DecideByProviderAsync(other,business,customerRequest.Id,"granted",default)).Outcome==ConsentOutcome.Saved&&fake.Writes==3&&fake.Actor==other,"Provider decision delegates scoped actor and intent");
        var reminders=new ReminderFake();var reminderUseCase=new AppointmentReminderUseCases(reminders);
        Check(await reminderUseCase.SaveAsync(actor,business,booking.Id,new(false,3,"days",true,false),default)==BookingOutcome.Invalid&&reminders.Writes==0,"Disabled reminder cannot enable SMS");
        Check(await reminderUseCase.SaveAsync(actor,business,booking.Id,new(true,3,"days",false,false),default)==BookingOutcome.Saved&&reminders.Writes==1,"Valid reminder delegates scoped preference");
        Console.WriteLine("Ten context aggregates, transition and validation invariants, plus real application-port dispatch passed.");
    }
    private static void Throws(Action action,string name){try{action();}catch(ArgumentException){return;}throw new Exception(name);}
    private static void Check(bool value,string name){if(!value)throw new Exception(name);}
    private sealed class QrFake:ICheckInTokens,IMembershipInvitationTokens
    {
        public int Redeems;
        Task<CheckInGrant?> ICheckInTokens.IssueAsync(Guid actor,Guid business,CancellationToken ct)=>throw new NotSupportedException();
        Task<MembershipInviteGrant?> IMembershipInvitationTokens.IssueAsync(Guid actor,Guid business,CancellationToken ct)=>throw new NotSupportedException();
        public Task<CheckInReceipt?> RedeemAsync(Guid actor,Guid business,string? code,CancellationToken ct){Redeems++;return Task.FromResult<CheckInReceipt?>(null);}
        public Task<ConsentResult> RedeemAsync(Guid actor,string? code,CancellationToken ct){Redeems++;return Task.FromResult(new ConsentResult(ConsentOutcome.NotFound));}
    }
    private sealed class InboxFake:INotificationInbox
    {
        public int Reads,Skip,Size;
        public Task<List<NotificationView>> ReadAsync(Guid account,bool customer,int skip,int take,CancellationToken ct)
        {Reads++;Skip=skip;Size=take;return Task.FromResult(new List<NotificationView>());}
        public Task<bool> MarkReadAsync(Guid account,bool customer,Guid id,CancellationToken ct)=>throw new NotSupportedException();
    }
    private sealed class ScheduleFake:IBusinessSchedule
    {
        public int Writes;
        public Task<WorkSchedule?> ReadAsync(Guid actor,Guid business,CancellationToken ct)=>throw new NotSupportedException();
        public Task<BookingOutcome> SaveAsync(Guid actor,Guid business,WorkSchedule schedule,CancellationToken ct){Writes++;return Task.FromResult(BookingOutcome.Saved);}
    }
    private sealed class CheckoutFake:ISandboxPayments
    {
        public int Writes;
        public Task<PaymentResult> InitiateAsync(Guid actor,Guid business,Guid request,string? purpose,string? amount,Guid? plan,CancellationToken ct){Writes++;return Task.FromResult(new PaymentResult(PaymentOutcome.Saved));}
        public Task<SandboxCheckout?> CheckoutAsync(Guid actor,Guid id,CancellationToken ct)=>throw new NotSupportedException();
        public Task<PaymentOutcome> DecideAsync(Guid actor,Guid id,string? decision,CancellationToken ct){Writes++;return Task.FromResult(PaymentOutcome.Saved);}
    }
    private sealed class ConsentFake:ICustomerConsent
    {
        public int Writes;public Guid Actor;
        public Task<ConsentResult> RequestAsync(Guid actor,Guid business,string mobile,CancellationToken ct){Writes++;Actor=actor;return Task.FromResult(new ConsentResult(ConsentOutcome.Saved));}
        public Task<ConsentResult> DecideAsync(Guid actor,Guid relationship,string decision,CancellationToken ct){Writes++;Actor=actor;return Task.FromResult(new ConsentResult(ConsentOutcome.Saved));}
        public Task<ConsentResult> RequestByCustomerAsync(Guid actor,Guid business,CancellationToken ct){Writes++;Actor=actor;return Task.FromResult(new ConsentResult(ConsentOutcome.Saved));}
        public Task<ConsentResult> DecideByProviderAsync(Guid actor,Guid business,Guid relationship,string decision,CancellationToken ct){Writes++;Actor=actor;return Task.FromResult(new ConsentResult(ConsentOutcome.Saved));}
        public Task<List<CustomerConsentView>> CustomerRequestsAsync(Guid customer,CancellationToken ct)=>throw new NotSupportedException();
        public Task<List<ProviderConsentView>?> ProviderRequestsAsync(Guid provider,Guid business,CancellationToken ct)=>throw new NotSupportedException();
    }
    private sealed class ReminderFake:IAppointmentReminderStore
    {
        public int Writes;
        public Task<AppointmentReminderPreference?> ReadAsync(Guid account,Guid business,Guid booking,CancellationToken ct)=>throw new NotSupportedException();
        public Task<BookingOutcome> SaveAsync(Guid account,Guid business,Guid booking,AppointmentReminderPreference value,CancellationToken ct){Writes++;return Task.FromResult(BookingOutcome.Saved);}
        public Task<int> GenerateAsync(CancellationToken ct)=>throw new NotSupportedException();
    }
}
