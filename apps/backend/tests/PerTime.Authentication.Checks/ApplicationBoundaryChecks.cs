using Microsoft.EntityFrameworkCore;
using PerTime.Api;
using PerTime.Operations;
using PerTime.Operations.Bookings.Application;
using PerTime.Operations.Postgres;

internal static class ApplicationBoundaryChecks
{
    public static async Task RunAsync()
    {
        var core=typeof(IBookingEngine).Assembly;
        Check(!core.GetReferencedAssemblies().Any(a=>a.Name is { } n&&
            (n.StartsWith("Microsoft.EntityFrameworkCore")||n.StartsWith("Npgsql")||n.StartsWith("Microsoft.AspNetCore")||n.Contains("Postgres"))),
            "Application/domain assembly must not depend on presentation or persistence");

        var domain = typeof(Booking).Assembly;
        var identityDomain = typeof(PerTime.Identity.OtpChallenge).Assembly;
        var identityApplication = typeof(PerTime.Identity.IOtpChallenges).Assembly;
        var transport = typeof(AccountAuthentication).Assembly;
        var delivery = typeof(KavenegarSms).Assembly;
        Check(domain != core && identityDomain != identityApplication &&
            domain.GetReferencedAssemblies().All(a => !a.Name!.StartsWith("PerTime.") || a.Name=="PerTime.Operations.SharedKernel") &&
            identityDomain.GetReferencedAssemblies().All(a => !a.Name!.StartsWith("PerTime.")),
            "Domain models must inhabit independent assemblies with only pure shared kernel references");
        Check(transport.GetName().Name == "PerTime.Presentation.Http" &&
            delivery.GetName().Name == "PerTime.NotificationAdapters" &&
            typeof(RuntimeComposition).Assembly.GetName().Name == "PerTime.Hosting",
            "HTTP, delivery adapters and real composition must inhabit independent assemblies");
        foreach (var adapter in new[] { transport, delivery })
            Check(!adapter.GetReferencedAssemblies().Any(a => a.Name!.Contains("Postgres") ||
                a.Name.StartsWith("Microsoft.EntityFrameworkCore") || a.Name.StartsWith("Npgsql") ||
                a.Name == "PerTime.Api" || a.Name == "PerTime.Hosting" || a.Name == "PerTime.LocalWorkspace"),
                "HTTP and delivery adapters must not reference the executable, composition or persistence");
#if LOCAL_ACCEPTANCE_TEST
        Check(typeof(WorkspaceIdentity).Assembly.GetName().Name == "PerTime.LocalWorkspace",
            "Local acceptance code must be compiled into its own assembly");
#endif

        var contexts=new (string,Type,Type)[]{
            ("Accounts",typeof(Account),typeof(VerifiedAccountAccess)),
            ("Administration",typeof(PlatformSettings),typeof(AdministrationQueries)),
            ("Bookings",typeof(Booking),typeof(BookingCommands)),
            ("Businesses",typeof(Business),typeof(BusinessProfileCommands)),
            ("Catalog",typeof(ServiceCategory),typeof(CatalogCommands)),
            ("Commerce",typeof(PaymentIntent),typeof(SubscriptionUseCases)),
            ("Notifications",typeof(SmsDelivery),typeof(AppointmentReminderUseCases)),
            ("Relationships",typeof(CustomerRelationship),typeof(ConsentUseCases)),
            ("Support",typeof(SupportTicket),typeof(SupportUseCases)),
            ("Visits",typeof(ServiceVisit),typeof(VisitUseCases))};
        foreach(var (name,root,handler) in contexts)
        {
            Check(root.Assembly.GetName().Name=="PerTime.Operations."+name+".Domain","Aggregate ownership: "+name);
            Check(handler.Assembly.GetName().Name=="PerTime.Operations."+name+".Application","Use case ownership: "+name);
            Check(root.GetProperties().All(p=>p.GetSetMethod() is null),"Aggregate state setters must not be public: "+name);
            Check(root.Assembly.GetReferencedAssemblies().All(a=>!a.Name!.StartsWith("PerTime.")||a.Name=="PerTime.Operations.SharedKernel"),"Domain dependencies: "+name);
            Check(handler.Assembly.GetReferencedAssemblies().All(a=>!a.Name!.Contains("Postgres")&&!a.Name.StartsWith("Microsoft.EntityFrameworkCore")&&!a.Name.StartsWith("Microsoft.AspNetCore")&&!a.Name.StartsWith("Npgsql")),"Pure Application: "+name);
        }
        Check(contexts.Select(x=>x.Item2.Assembly).Distinct().Count()==10&&contexts.Select(x=>x.Item3.Assembly).Distinct().Count()==10,"Real separate context assemblies");

        // The real API's composition method must supply the ports (not a test-only wiring).
        // Resolving scoped query/transaction adapters never opens this disposable connection.
        var services=new ServiceCollection();
        services.AddLogging();
        const string connection="Host=127.0.0.1;Database=pertime_test_architecture;Username=pertime_test";
        var config=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{
            ["ConnectionStrings:PerTime"]=connection,["Operations:AppointmentReminderWorkerEnabled"]="false"
        }).Build();
        services.AddDbContext<OperationsDbContext>(o=>o.UseNpgsql(connection));
        services.AddPerTimeRuntime(config);
        services.AddSingleton<BookingRealtimeBus>(); // same composition hook as the synthetic HTTP host
        using(var provider=services.BuildServiceProvider(new ServiceProviderOptions{ValidateScopes=true}))
        using(var scope=provider.CreateScope())
        {
            Type[] ports=[typeof(IAccountSessions),typeof(ICustomerAccounts),typeof(IAccountDirectory),typeof(IOperationsReadQueries),
                typeof(IBusinessDiscoveryQueries),typeof(INotificationInbox),typeof(IRecentBookingReadStoreFactory),typeof(ISavedBusinessPreferences),
                typeof(IRecurringDueQueries),typeof(IRecurringDueWrites),typeof(IInternalReminderGenerator),typeof(IAppointmentReminderStore),
                typeof(IAppointmentPushStore),typeof(IBookingEngine),typeof(IBusinessSchedule),typeof(ICheckInTokens),typeof(ISubscriptions),
                typeof(ISmsWallet),typeof(ISmsOutbox),typeof(ISmsTariffs),typeof(IPaymentSettlement),typeof(ICustomerConsent),
                typeof(IMembershipInvitationTokens),typeof(ISupportTickets),typeof(IAdminReports),typeof(IAdminFinancialReports),
                typeof(IAdminBusinesses),typeof(IAdminCatalog),typeof(IProviderBusinesses),typeof(IBusinessPhotos),typeof(IProviderVisits),typeof(ICapacityAlerts),typeof(IPlatformReminderSettings)];
            foreach(var port in ports)
            {
                var adapter=scope.ServiceProvider.GetRequiredService(port);
                Check(port.Assembly.GetName().Name!.StartsWith("PerTime.Operations.")&&port.Assembly.GetName().Name!.EndsWith(".Application")&&port.IsAssignableFrom(adapter.GetType())&&adapter.GetType().Assembly==typeof(OperationsDbContext).Assembly,
                    $"Typed adapter missing or wrong layer: {port.Name}");
                Check(ReferenceEquals(adapter,scope.ServiceProvider.GetRequiredService(port)),"Port lifetime must be scoped");
                foreach(var method in port.GetMethods())
                    Check(!ExposesPersistence(method.ReturnType)&&method.GetParameters().All(p=>!ExposesPersistence(p.ParameterType)),
                        $"Persistence details leaked by {port.Name}.{method.Name}");
            }
            Check(scope.ServiceProvider.GetRequiredService<VerifiedAccountAccess>() is not null&&
                scope.ServiceProvider.GetRequiredService<BookingCommands>() is not null&&
                scope.ServiceProvider.GetRequiredService<RecentCustomerBookingQuery>() is not null,"Application use cases are composed");
            var useCases=new[]{typeof(ConsentUseCases),typeof(SupportUseCases),typeof(VisitUseCases),typeof(BusinessProfileCommands),typeof(PlatformReminderUseCases),typeof(AdministrationQueries),typeof(CatalogCommands),typeof(SubscriptionUseCases),typeof(AppointmentReminderUseCases),typeof(WalletUseCases),typeof(ScheduleUseCases),typeof(RelationshipQrUseCases),typeof(NotificationInboxUseCases)};
            foreach(var useCase in useCases)Check(scope.ServiceProvider.GetRequiredService(useCase).GetType()==useCase&&useCase.Assembly.GetName().Name!.EndsWith(".Application"),"Actual use case registration: "+useCase.Name);
            Check(scope.ServiceProvider.GetService<ISandboxPayments>() is null&&scope.ServiceProvider.GetService<SandboxCheckoutUseCases>() is null,"Ordinary composition must not register synthetic payment port");
        }

        var actor=Guid.NewGuid();var business=Guid.NewGuid();var service=Guid.NewGuid();var booking=Guid.NewGuid();
        var change=new BookingChange(actor,Guid.NewGuid());
        var fake=new BookingFake();var events=new Changes();var commands=new BookingCommands(fake,events);
        var slot=new BookingSlot(new DateOnly(2026,1,1),new TimeOnly(9,0),new TimeOnly(10,0));
        fake.Next=new(BookingOutcome.Conflict);
        Check((await commands.CreateAsync(actor,business,service,slot,default)).Outcome==BookingOutcome.Conflict&&events.Seen.Count==0,
            "Rejected booking must not emit a change");
        fake.Next=new(BookingOutcome.Saved,booking,change);
        Check((await commands.CreateAsync(actor,business,service,slot,default)).BookingId==booking&&events.Seen.SequenceEqual([change]),
            "Committed booking publishes exactly one application change");
        fake.Next=new(BookingOutcome.Saved,booking);
        await commands.ChangeAsync(actor,false,business,booking,"cancelled",null,default);
        Check(events.Seen.Count==1,"Idempotent replay emits no new change");
        fake.Next=new(BookingOutcome.Saved,booking,change);
        await commands.ChangeAsync(actor,true,business,booking,"accepted",null,default);
        Check(events.Seen.Count==2,"Committed transitions publish once");

        var accountFake=new AccountFake();var access=new VerifiedAccountAccess(accountFake,accountFake,accountFake);
        const string syntheticMobile="+989000009999";
        Check(await access.SignInAsync(syntheticMobile,"customer",false,default) is null&&accountFake.Registered.Count==0,"Unknown live account must not auto-register");
        accountFake.Exists=true;
        Check((await access.SignInAsync(syntheticMobile,"customer",false,default))?.Identity.Role=="customer"&&accountFake.Registered.Count==0,
            "Known live account uses existing identity, never creates a role");
        Check(await access.SignInAsync(syntheticMobile,"admin",true,default) is null&&accountFake.Registered.Count==0,"Isolated self-service must never grant admin");
        Check((await access.SignInAsync(syntheticMobile,"provider",true,default))?.Identity.Role=="provider"&&accountFake.Registered.SequenceEqual(["provider"]),
            "Isolated self-service selects only the verified provider role");
        Check((await access.RegisterAsync(syntheticMobile,"Synthetic",false,default))?.Identity.Role=="customer"&&accountFake.Registered.SequenceEqual(["provider","customer"]),
            "Explicit registration selects only customer or provider");
        Check(accountFake.LastLifetime==TimeSpan.FromHours(24),"Preserve absolute session lifetime");

        Check(BusinessDiscovery.Parse(0,null,null,null,null,null) is null&&BusinessDiscovery.Parse(12,business,null,null,null,false) is null&&
            BusinessDiscovery.Parse(12,null,null,"  كي\u200c  ",null,true)?.Phrase=="کی ","Discovery validation and Persian normalization are pure");
        var days=Enumerable.Range(0,7).Select(_=>new ScheduleDay(false,"09:00","13:00",false,"15:00","18:00")).ToArray();
        var day=new DateOnly(2026,1,1);days[((int)day.DayOfWeek+1)%7]=new(true,"09:00","13:00",true,"15:00","18:00");
        Check(WorkScheduleRules.Normalize(new(days,[]),out var intervals)&&WorkScheduleRules.Covers(day,new(9,0),new(10,0),[],intervals)&&
            !WorkScheduleRules.Covers(day,new(12,0),new(16,0),[],intervals)&&!WorkScheduleRules.Covers(day,new(9,0),new(10,0),[day],intervals),"Working hours preserve active booking coverage and breaks");
        var field=new VisitSnapshot(Guid.NewGuid(),"Mileage","number",true,[],"");
        var normalized=VisitFieldValues.NormalizeAll([field],[new(field.Id,"۱۲۳٫۵")]);
        Check(normalized?[field.Id]=="123.5"&&VisitFieldValues.NormalizeAll([field],[]) is null&&VisitFieldValues.NormalizeAll([field],[new(field.Id,"1"),new(field.Id,"2")]) is null,
            "Field snapshots enforce required value, Persian numeral normalization and unique inputs");
        Check(TicketLifecycle.CanReply("open")&&!TicketLifecycle.CanReply("resolved")&&TicketLifecycle.ReplyStatus("admin","open")=="in_progress"&&
            !TicketLifecycle.CanRequestStatus("customer","resolved")&&!TicketLifecycle.CanTransition("closed","in_progress")&&TicketLifecycle.CanTransition("resolved","closed"),
            "Support lifecycle preserves centralized transitions");
        Console.WriteLine("Application boundary: 33 scoped ports, pure assembly, committed booking events, verified-account roles, discovery, schedule, field and support policy checks passed.");
    }

    private static bool ExposesPersistence(Type type)=>type.Namespace?.StartsWith("Microsoft.EntityFrameworkCore")==true||
        type.Namespace?.StartsWith("PerTime.Operations.Postgres")==true||type.Namespace?.StartsWith("Npgsql")==true||
        type.IsGenericType&&(type.GetGenericTypeDefinition()==typeof(IQueryable<>)||type.GetGenericArguments().Any(ExposesPersistence))||
        type.HasElementType&&type.GetElementType() is { } child&&ExposesPersistence(child);
    private static void Check(bool success,string label){if(!success)throw new InvalidOperationException(label);}

    private sealed class Changes:IBookingChangePublisher
    {
        public List<BookingChange> Seen {get;}=[];
        public void Publish(BookingChange change)=>Seen.Add(change);
    }
    private sealed class BookingFake:IBookingEngine
    {
        public BookingResult Next {get;set;}=new(BookingOutcome.Invalid);
        public Task<BookingResult> CreateAsync(Guid a,Guid b,Guid s,BookingSlot slot,CancellationToken ct)=>Task.FromResult(Next);
        public Task<BookingResult> ChangeAsync(Guid a,bool p,Guid b,Guid id,string action,BookingSlot? slot,CancellationToken ct)=>Task.FromResult(Next);
        public Task<BookingOptions?> OptionsAsync(Guid a,Guid b,CancellationToken ct)=>throw new NotSupportedException();
        public Task<IReadOnlyList<AvailableBookingInterval>?> AvailabilityAsync(Guid a,Guid b,DateOnly date,Guid? exclude,CancellationToken ct,bool slots=false,Guid? serviceId=null)=>throw new NotSupportedException();
        public Task<BookingOutcome> SetCapacityAsync(Guid a,Guid b,int capacity,CancellationToken ct)=>throw new NotSupportedException();
    }
    private sealed class AccountFake:IAccountDirectory,ICustomerAccounts,IAccountSessions
    {
        private readonly Guid id=Guid.NewGuid();
        public bool Exists;
        public List<string> Registered {get;}=[];
        public TimeSpan LastLifetime;
        public Task<AccountProfileView?> ProfileAsync(Guid account,CancellationToken ct)=>throw new NotSupportedException();
        public Task<Guid?> FindVerifiedMobileAsync(string m,CancellationToken ct)=>Task.FromResult(Exists?(Guid?)id:null);
        public Task<Guid> RegisterVerifiedAsync(string m,string name,CancellationToken ct){Registered.Add("customer");return Task.FromResult(id);}
        public Task<Guid> RegisterProviderVerifiedAsync(string m,string name,CancellationToken ct){Registered.Add("provider");return Task.FromResult(id);}
        public Task<IssuedSession?> IssueAsync(Guid accountId,string role,TimeSpan lifetime,CancellationToken ct)
        {
            LastLifetime=lifetime;
            return Task.FromResult<IssuedSession?>(new(){Identity=new(Guid.NewGuid(),accountId,role,DateTimeOffset.UnixEpoch+lifetime),Token="synthetic-test"});
        }
        public Task<SessionIdentity?> ValidateAsync(string? token,CancellationToken ct)=>throw new NotSupportedException();
        public Task RevokeAsync(string? token,CancellationToken ct)=>throw new NotSupportedException();
        public Task<bool> RevokeForRoleAsync(string? token,string role,CancellationToken ct)=>throw new NotSupportedException();
    }
}
