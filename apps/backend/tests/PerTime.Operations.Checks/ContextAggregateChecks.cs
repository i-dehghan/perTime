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
