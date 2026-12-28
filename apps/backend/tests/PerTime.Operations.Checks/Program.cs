using Microsoft.EntityFrameworkCore;
using Npgsql;
using PerTime.Operations;
using PerTime.Operations.Postgres;

ServiceRecurrenceChecks.Run();
BookingLifecycleChecks.Run();
await LocalBookingCommandChecks.RunAsync();
await ContextAggregateChecks.RunAsync();
if(args.Contains("--domain-only",StringComparer.Ordinal))return;
var connection=Environment.GetEnvironmentVariable("PERTIME_OPERATIONS_TEST_CONNECTION")??throw new InvalidOperationException("Set a disposable local PostgreSQL test connection.");
var parsed=new NpgsqlConnectionStringBuilder(connection);
if(parsed.Host is not ("127.0.0.1" or "localhost" or "::1") || parsed.Database is null||!parsed.Database.StartsWith("pertime_test_",StringComparison.Ordinal))
    throw new InvalidOperationException("Only a disposable loopback test database is permitted.");
await using var db=new OperationsDbContext(OperationsDbContext.Configure(new DbContextOptionsBuilder<OperationsDbContext>(),connection).Options);
await db.Database.MigrateAsync();await db.Database.MigrateAsync();
if((await db.Database.GetPendingMigrationsAsync()).Any()||!(await db.Database.GetAppliedMigrationsAsync()).Any()) throw new Exception("Migration missing.");
Console.WriteLine("Operations migrations applied twice; no pending migration.");
var now=DateTimeOffset.UtcNow;
var owner=new Account{Id=Guid.NewGuid(),Mobile="+989000000001",DisplayName="Synthetic provider",CreatedUtc=now};
var customer=new Account{Id=Guid.NewGuid(),Mobile="+989000000002",DisplayName="Synthetic customer",CreatedUtc=now};
var cat=new ServiceCategory{Id=Guid.NewGuid(),Name="Synthetic service"};
var b1=new Business{Id=Guid.NewGuid(),OwnerAccountId=owner.Id,CategoryId=cat.Id,Name="Synthetic one",CreatedUtc=now};
var b2=new Business{Id=Guid.NewGuid(),OwnerAccountId=owner.Id,CategoryId=cat.Id,Name="Synthetic two",CreatedUtc=now};
var relation=new CustomerRelationship{Id=Guid.NewGuid(),BusinessId=b1.Id,CustomerAccountId=customer.Id,Mobile=customer.Mobile,DisplayName=customer.DisplayName,ConsentState="granted",ConsentedUtc=now,CreatedUtc=now};
var svc1=new BusinessService{Id=Guid.NewGuid(),BusinessId=b1.Id,CategoryId=cat.Id,Name="Synthetic service",IntervalDays=30};
var svc2=new BusinessService{Id=Guid.NewGuid(),BusinessId=b2.Id,CategoryId=cat.Id,Name="Other service",IntervalDays=60};
var date=DateOnly.FromDateTime(DateTime.UtcNow);
db.AddRange(owner,customer,cat,b1,b2,relation,svc1,svc2);await db.SaveChangesAsync();
db.ChangeTracker.Clear();
async Task Reject(object entity,string description)
{
    db.Add(entity);
    try{await db.SaveChangesAsync();throw new Exception("Unexpected success: "+description);}
    catch(DbUpdateException){db.ChangeTracker.Clear();Console.WriteLine("Rejected: "+description);}
}
await Reject(new Account{Id=Guid.NewGuid(),Mobile=owner.Mobile,DisplayName="Duplicate",CreatedUtc=now},"duplicate account mobile");
await Reject(new AccountRole{AccountId=owner.Id,Role="unknown"},"unsupported role");
await Reject(new CustomerRelationship{Id=Guid.NewGuid(),BusinessId=b2.Id,Mobile="+989000000003",DisplayName="Pending",ConsentState="granted",CreatedUtc=now},"granted consent without account/timestamp");
await Reject(new BusinessService{Id=Guid.NewGuid(),BusinessId=b1.Id,CategoryId=cat.Id,Name="Invalid interval",IntervalDays=0},"invalid service interval");
await Reject(new ServiceVisit{Id=Guid.NewGuid(),BusinessId=b1.Id,CustomerRelationshipId=relation.Id,BusinessServiceId=svc2.Id,ServiceName="Cross tenant",VisitedOn=date,BaseDue=date.AddDays(1),ProviderDue=date.AddDays(1),CreatedUtc=now},"cross-business visit");
var visit=new ServiceVisit{Id=Guid.NewGuid(),BusinessId=b1.Id,CustomerRelationshipId=relation.Id,BusinessServiceId=svc1.Id,ServiceName=svc1.Name,VisitedOn=date,BaseDue=date.AddDays(30),ProviderDue=date.AddDays(30),CreatedUtc=now};
db.Visits.Add(visit);await db.SaveChangesAsync();db.ChangeTracker.Clear();
await Reject(new WorkInterval{Id=Guid.NewGuid(),BusinessId=b1.Id,Weekday=1,Ordinal=1,Start=new(12,0),End=new(9,0)},"invalid working hours");
await Reject(new Booking{Id=Guid.NewGuid(),BusinessId=b2.Id,CustomerRelationshipId=relation.Id,BusinessServiceId=svc2.Id,Date=date.AddDays(1),Start=new(9,0),End=new(10,0),CreatedUtc=now},"cross-business booking");
var msg=new Notification{Id=Guid.NewGuid(),RecipientAccountId=customer.Id,BusinessId=b1.Id,SourceKey="synthetic:1",Kind="reminder",Message="Synthetic notice",CreatedUtc=now};
db.Notifications.Add(msg);await db.SaveChangesAsync();db.ChangeTracker.Clear();
await Reject(new Notification{Id=Guid.NewGuid(),RecipientAccountId=customer.Id,BusinessId=b1.Id,SourceKey=msg.SourceKey,Kind="reminder",Message="Duplicate",CreatedUtc=now},"duplicate reminder source");
if(await db.Visits.CountAsync()!=1||await db.Notifications.CountAsync()!=1)throw new Exception("Valid synthetic records not retained.");
Console.WriteLine("PostgreSQL operations persistence, referential integrity and constraint checks passed.");
db.AccountRoles.Add(new AccountRole{AccountId=customer.Id,Role="customer"});await db.SaveChangesAsync();
var clock=new AdjustableClock(now);var store=new AccountSessions(db,clock);
if(await store.IssueAsync(customer.Id,"admin",TimeSpan.FromHours(1),default) is not null)throw new Exception("Unassigned role issued.");
var session=await store.IssueAsync(customer.Id,"customer",TimeSpan.FromHours(1),default)??throw new Exception("Session not issued.");
var stored=await db.AccountSessions.AsNoTracking().SingleAsync(s=>s.Id==session.Identity.SessionId);
if(stored.TokenDigest==session.Token||stored.TokenDigest.Length!=64||await store.ValidateAsync(session.Token,default) is null)throw new Exception("Session token persistence invalid.");
if(await store.ValidateAsync("bad-token",default) is not null)throw new Exception("Invalid token accepted.");
clock.Now=now.AddHours(2);
if(await store.ValidateAsync(session.Token,default) is not null)throw new Exception("Expired session accepted.");
clock.Now=now.AddMinutes(2);
await store.RevokeAsync(session.Token,default);await store.RevokeAsync(session.Token,default);
if(await store.ValidateAsync(session.Token,default) is not null)throw new Exception("Revoked session accepted.");
Console.WriteLine("Opaque session issue, role validation, expiration, digest storage and revocation passed.");
// Registration uses the unique account index as a concurrency arbiter.
const string freshMobile = "+989000000055";
var registrations = await Task.WhenAll(Enumerable.Range(0, 10).Select(async i =>
{
    await using var separate = new OperationsDbContext(OperationsDbContext.Configure(new(), connection).Options);
    return await new CustomerAccounts(separate, clock).RegisterVerifiedAsync(freshMobile, "Synthetic registration", default);
}));
if (registrations.Distinct().Count() != 1) throw new Exception("Duplicate global accounts.");
var registered = await db.Accounts.AsNoTracking().SingleAsync(a => a.Mobile == freshMobile);
if (await db.AccountRoles.CountAsync(r => r.AccountId == registered.Id) != 1 ||
    !await db.AccountRoles.AnyAsync(r => r.AccountId == registered.Id && r.Role == "customer"))
    throw new Exception("Unexpected registration roles.");
await new CustomerAccounts(db, clock).RegisterVerifiedAsync(freshMobile, "Do not replace name", default);
if ((await db.Accounts.AsNoTracking().SingleAsync(a => a.Id == registered.Id)).DisplayName != "Synthetic registration")
    throw new Exception("Registration changed an existing profile.");
var originalId = await new CustomerAccounts(db, clock).RegisterVerifiedAsync(owner.Mobile, "Do not replace owner", default);
if (originalId != owner.Id) throw new Exception("Registration duplicated existing account.");
Console.WriteLine("Concurrent global customer registration, role restriction and profile preservation passed.");
db.AccountRoles.Add(new AccountRole {AccountId=owner.Id, Role="provider"});
var pending = new CustomerRelationship{Id=Guid.NewGuid(), BusinessId=b1.Id, Mobile=freshMobile, CustomerAccountId=registered.Id, DisplayName="Pending", ConsentState="pending", CreatedUtc=now};
var wrongBinding = new CustomerRelationship{Id=Guid.NewGuid(),BusinessId=b2.Id,Mobile="+989000000099",CustomerAccountId=registered.Id,DisplayName="Mismatch",ConsentState="granted",ConsentedUtc=now,CreatedUtc=now};
db.AddRange(pending, wrongBinding); await db.SaveChangesAsync();
var scope = new TenantScope(db);
if (await scope.ProviderCustomers(owner.Id,b1.Id).CountAsync()!=1 ||
    await scope.ProviderCustomers(customer.Id,b1.Id).AnyAsync() ||
    await scope.ProviderCustomers(owner.Id,b2.Id).AnyAsync() ||
    await scope.CustomerRelationships(registered.Id).AnyAsync() ||
    await scope.CustomerVisits(customer.Id,b2.Id).AnyAsync() ||
    await scope.CustomerVisits(customer.Id,b1.Id).CountAsync()!=1)
    throw new Exception("Tenant/consent scope failed.");
var recurring = new RecurringDueQueries(db, scope);
var newer = new ServiceVisit{Id=Guid.NewGuid(), BusinessId=b1.Id, CustomerRelationshipId=relation.Id, BusinessServiceId=svc1.Id, ServiceName=svc1.Name, VisitedOn=date.AddDays(1), BaseDue=date.AddDays(31), ProviderDue=date.AddDays(32), CreatedUtc=now.AddDays(1)};
db.Visits.Add(newer);
db.ReminderPreferences.Add(new ReminderPreference { CustomerRelationshipId=relation.Id, Weekdays=1 << (int)DayOfWeek.Saturday, Enabled=false, LeadDays=4 });
db.DueOverrides.AddRange(
    new VisitDueOverride { AccountId=customer.Id, VisitId=newer.Id, OverrideDate=date.AddDays(45), UpdatedUtc=now },
    new VisitDueOverride { AccountId=owner.Id, VisitId=newer.Id, OverrideDate=date.AddDays(46), UpdatedUtc=now });
await db.SaveChangesAsync();
var obligation=(await recurring.ForCustomer(customer.Id,b1.Id,0,50,default)).Single();
if(obligation.VisitId!=newer.Id || obligation.BaseDue!=date.AddDays(31) || obligation.ProviderDue!=date.AddDays(32) ||
   obligation.SuggestedDue.DayOfWeek!=DayOfWeek.Saturday || obligation.EffectiveDue!=date.AddDays(45) ||
   obligation.RemindersEnabled || obligation.LeadDays!=4)
    throw new Exception("Recurring calculation, latest-visit grouping or override precedence failed.");
if((await recurring.ForProvider(owner.Id,b1.Id,0,50,default)).Single().VisitId!=newer.Id ||
   (await recurring.ForProvider(customer.Id,b1.Id,0,50,default)).Count!=0 ||
   (await recurring.ForCustomer(customer.Id,b2.Id,0,50,default)).Count!=0)
    throw new Exception("Recurring tenant isolation failed.");
if(RecurringDue.Suggest(new DateOnly(2024,2,29),1 << (int)DayOfWeek.Saturday)!=new DateOnly(2024,3,2) ||
   RecurringDue.Suggest(new DateOnly(2024,2,29),0)!=new DateOnly(2024,2,29) ||
   RecurringDue.Effective(new DateOnly(2024,2,29),new DateOnly(2024,3,2),new DateOnly(2024,2,28))!=new DateOnly(2024,3,2))
    throw new Exception("Calendar boundary or invalid override failed.");
Console.WriteLine("Recurring latest visit, calendar, preference, override, role and consent checks passed.");
// Only due, enabled, granted preferences create internal notifications.
clock.Now=now.AddDays(43);
await db.ReminderPreferences.Where(p=>p.CustomerRelationshipId==relation.Id).ExecuteUpdateAsync(set=>set.SetProperty(p=>p.Enabled,true));
var generated = await Task.WhenAll(Enumerable.Range(0,6).Select(async _ =>
{
    await using var separate = new OperationsDbContext(OperationsDbContext.Configure(new(),connection).Options);
    var scoped = new TenantScope(separate);
    return await new InternalReminderGenerator(separate,new RecurringDueQueries(separate,scoped),scoped,clock).GenerateAsync(default);
}));
if(generated.Sum()!=1 || await db.Notifications.CountAsync(n=>n.Kind=="recurring_due"&&n.RecipientAccountId==customer.Id)!=1)
    throw new Exception("Concurrent reminders were not deduplicated.");
var worker=new InternalReminderGenerator(db,recurring,scope,clock);
if(await worker.GenerateAsync(default)!=0)throw new Exception("Retry produced duplicate reminder.");
Console.WriteLine("Concurrent durable internal reminder generation and retry deduplication passed.");
await db.CustomerRelationships.Where(r=>r.Id==relation.Id).ExecuteUpdateAsync(set=>set.SetProperty(r=>r.ConsentState,"revoked"));
if(await scope.CustomerVisits(customer.Id,b1.Id).AnyAsync() || await scope.ProviderVisits(owner.Id,b1.Id).AnyAsync())
    throw new Exception("Revocation did not hide private records.");
var writes = new RecurringDueWrites(db, scope, clock);
if (await writes.SavePreferencesAsync(customer.Id,b1.Id,0,true,4,default) != DueWriteResult.NotFound ||
    await writes.SaveOverrideAsync(customer.Id,b1.Id,newer.Id,date.AddDays(40),default) != DueWriteResult.NotFound)
    throw new Exception("Revoked customer write succeeded.");
if((await recurring.ForCustomer(customer.Id,b1.Id,0,50,default)).Count!=0) throw new Exception("Revoked recurring obligation visible.");
if(await worker.GenerateAsync(default)!=0)throw new Exception("Revoked reminder generated.");
if(!await db.Visits.AnyAsync(v=>v.Id==visit.Id)) throw new Exception("Revocation deleted historical visit.");
Console.WriteLine("Tenant scope, pending and mismatched identity isolation, revocation, history retention passed.");
// Arbitrary configured duration, non-hour openings, breaks, partial capacity and past time.
var slotWindows=new (TimeOnly Start,TimeOnly End)[]{(new(9,10),new(11,10)),(new(12,0),new(14,0))};
var slotFree=BookingAvailability.FreeIntervals(slotWindows,[(new TimeOnly(9,55),new TimeOnly(10,5))],[],1,9*60+20);
var configuredSlots=BookingAvailability.Slots(slotWindows,slotFree,45);
if(!configuredSlots.SequenceEqual(new[]{new AvailableBookingInterval("12:00","12:45"),new AvailableBookingInterval("12:45","13:30")})||
   !BookingAvailability.IsSlot(new(9,10),new(11,10),new(9,55),new(10,40),45)||
   BookingAvailability.IsSlot(new(9,10),new(11,10),new(10,5),new(10,50),45))
    throw new Exception("Configured slots must align to each shift; past/occupied/partial slots are unavailable.");
// Real booking engine capacity and global-account concurrency on separate DB contexts.
var bookingDate=date.AddDays(60);var bookingWeekday=((int)bookingDate.DayOfWeek+1)%7;
var bookBusiness=new Business{Id=Guid.NewGuid(),OwnerAccountId=owner.Id,Name="Booking fixture",CreatedUtc=now,CategoryId=cat.Id};
var crossBusiness=new Business{Id=Guid.NewGuid(),OwnerAccountId=owner.Id,Name="Cross booking fixture",CreatedUtc=now};
var bookingService=new BusinessService{Id=Guid.NewGuid(),BusinessId=bookBusiness.Id,CategoryId=cat.Id,Name="Booking service",IntervalDays=30};
var crossService=new BusinessService{Id=Guid.NewGuid(),BusinessId=crossBusiness.Id,CategoryId=cat.Id,Name="Cross service",IntervalDays=30};
var third=new Account{Id=Guid.NewGuid(),Mobile="+989000000066",DisplayName="Third",CreatedUtc=now};
db.AddRange(bookBusiness,crossBusiness,bookingService,crossService,third,new AccountRole{AccountId=third.Id,Role="customer"},
    new WorkInterval{Id=Guid.NewGuid(),BusinessId=bookBusiness.Id,Weekday=bookingWeekday,Ordinal=1,Start=new(9,0),End=new(12,0)},
    new WorkInterval{Id=Guid.NewGuid(),BusinessId=crossBusiness.Id,Weekday=bookingWeekday,Ordinal=1,Start=new(9,0),End=new(12,0)},
    new CustomerRelationship{Id=Guid.NewGuid(),BusinessId=bookBusiness.Id,CustomerAccountId=customer.Id,Mobile=customer.Mobile,DisplayName=customer.DisplayName,ConsentState="granted",ConsentedUtc=now,CreatedUtc=now},
    new CustomerRelationship{Id=Guid.NewGuid(),BusinessId=bookBusiness.Id,CustomerAccountId=registered.Id,Mobile=registered.Mobile,DisplayName=registered.DisplayName,ConsentState="granted",ConsentedUtc=now,CreatedUtc=now},
    new CustomerRelationship{Id=Guid.NewGuid(),BusinessId=bookBusiness.Id,CustomerAccountId=third.Id,Mobile=third.Mobile,DisplayName=third.DisplayName,ConsentState="granted",ConsentedUtc=now,CreatedUtc=now},
    new CustomerRelationship{Id=Guid.NewGuid(),BusinessId=crossBusiness.Id,CustomerAccountId=customer.Id,Mobile=customer.Mobile,DisplayName=customer.DisplayName,ConsentState="granted",ConsentedUtc=now,CreatedUtc=now});
await db.SaveChangesAsync();
await RecentBookingChecks.Run(db,scope,customer,registered,bookBusiness,bookingService,clock);
var providerSchedule=new BusinessSchedule(db,scope,clock);
var editableSchedule=await providerSchedule.ReadAsync(owner.Id,bookBusiness.Id,default)??throw new Exception("Owner schedule missing.");
if(await providerSchedule.SaveAsync(owner.Id,bookBusiness.Id,editableSchedule with {SlotMinutes=30},default)!=BookingOutcome.Saved||
   (await providerSchedule.ReadAsync(owner.Id,bookBusiness.Id,default))?.SlotMinutes!=30||
   await providerSchedule.SaveAsync(owner.Id,bookBusiness.Id,editableSchedule with {SlotMinutes=4},default)!=BookingOutcome.Invalid||
   await providerSchedule.SaveAsync(owner.Id,bookBusiness.Id,editableSchedule with {SlotMinutes=60},default)!=BookingOutcome.Saved)
    throw new Exception("Incorrect owner-configured duration.");
var bookedSlot=new BookingSlot(bookingDate,new(9,0),new(10,0));
async Task<BookingResult> Compete(Guid accountId,Guid businessId,Guid serviceId,BookingSlot slot)
{
    await using var separate=new OperationsDbContext(OperationsDbContext.Configure(new(),connection).Options);
    return await new BookingEngine(separate,new TenantScope(separate),clock).CreateAsync(accountId,businessId,serviceId,slot,default);
}
var race=await Task.WhenAll(Compete(customer.Id,bookBusiness.Id,bookingService.Id,bookedSlot),Compete(registered.Id,bookBusiness.Id,bookingService.Id,bookedSlot));
if(race.Count(r=>r.Outcome==BookingOutcome.Saved)!=1||race.Count(r=>r.Outcome==BookingOutcome.Conflict)!=1)throw new Exception("Capacity-one race failed.");
var bookingEngine=new BookingEngine(db,scope,clock);
if((await Compete(third.Id,bookBusiness.Id,bookingService.Id,new(bookingDate,new(10,15),new(11,15)))).Outcome!=BookingOutcome.Conflict||
   (await Compete(third.Id,bookBusiness.Id,bookingService.Id,new(bookingDate,new(10,0),new(10,30)))).Outcome!=BookingOutcome.Conflict)
    throw new Exception("Unaligned or wrong-duration booking accepted.");
var exactSlots=await bookingEngine.AvailabilityAsync(third.Id,bookBusiness.Id,bookingDate,null,default,true);
if(exactSlots is null||exactSlots.Any(r=>r.End=="12:00"&&r.Start!="11:00"))
    throw new Exception("Availability did not offer exact slots.");
if(await bookingEngine.SetCapacityAsync(owner.Id,bookBusiness.Id,2,default)!=BookingOutcome.Saved)throw new Exception("Capacity update failed.");
var loser=race[0].Outcome==BookingOutcome.Saved?registered.Id:customer.Id;
var second=await Compete(loser,bookBusiness.Id,bookingService.Id,bookedSlot);
if(second.Outcome!=BookingOutcome.Saved|| (await Compete(third.Id,bookBusiness.Id,bookingService.Id,bookedSlot)).Outcome!=BookingOutcome.Conflict)
    throw new Exception("Capacity-two limit not enforced.");
var freeForThird=await bookingEngine.AvailabilityAsync(third.Id,bookBusiness.Id,bookingDate,null,default);
if(freeForThird is null||!freeForThird.SequenceEqual(new[]{new AvailableBookingInterval("10:00","12:00")}))
    throw new Exception("Availability did not respect full business capacity.");
var ownExclusion=await bookingEngine.AvailabilityAsync(loser,bookBusiness.Id,bookingDate,second.BookingId,default);
if(ownExclusion is null||!ownExclusion.SequenceEqual(new[]{new AvailableBookingInterval("09:00","12:00")})||
   await bookingEngine.AvailabilityAsync(third.Id,bookBusiness.Id,bookingDate,second.BookingId,default) is not null)
    throw new Exception("Availability exclusion did not enforce booking ownership.");
var crossFree=await bookingEngine.AvailabilityAsync(customer.Id,crossBusiness.Id,bookingDate,null,default);
if(crossFree is null||!crossFree.SequenceEqual(new[]{new AvailableBookingInterval("10:00","12:00")})||
   await bookingEngine.AvailabilityAsync(third.Id,crossBusiness.Id,bookingDate,null,default) is not null)
    throw new Exception("Availability did not enforce global-account conflicts and consent.");
if(await bookingEngine.SetCapacityAsync(owner.Id,bookBusiness.Id,1,default)!=BookingOutcome.Conflict)throw new Exception("Capacity reduction invalidated bookings.");
if((await Compete(customer.Id,crossBusiness.Id,crossService.Id,bookedSlot)).Outcome!=BookingOutcome.Conflict)throw new Exception("Cross-business customer clash accepted.");
var boundary=await Compete(third.Id,bookBusiness.Id,bookingService.Id,new(bookingDate,new(10,0),new(11,0)));
if(boundary.Outcome!=BookingOutcome.Saved)throw new Exception("Adjacent booking incorrectly rejected.");
if((await Compete(third.Id,bookBusiness.Id,bookingService.Id,new(bookingDate,new(11,30),new(12,30)))).Outcome!=BookingOutcome.Conflict)throw new Exception("Outside work hours accepted.");
var lifecycle=new ProviderBusinesses(db,scope,clock);
if((await lifecycle.SetServiceActiveAsync(customer.Id,bookBusiness.Id,bookingService.Id,false,default)).Outcome!=BusinessOutcome.NotFound||
   (await lifecycle.SetServiceActiveAsync(owner.Id,bookBusiness.Id,bookingService.Id,false,default)).Outcome!=BusinessOutcome.Saved||
   (await Compete(third.Id,bookBusiness.Id,bookingService.Id,new(bookingDate,new(11,0),new(12,0)))).Outcome!=BookingOutcome.NotFound)
    throw new Exception("Inactive service accepted a new booking or foreign mutation.");
if((await lifecycle.ServiceCatalogAsync(owner.Id,bookBusiness.Id,default))!.Single().IsActive||
   (await lifecycle.ServicesAsync(owner.Id,bookBusiness.Id,default))!.Count!=0)
    throw new Exception("Inactive service not retained distinctly from active offers.");
if(await providerSchedule.SaveAsync(owner.Id,bookBusiness.Id,editableSchedule with {SlotMinutes=45},default)!=BookingOutcome.Saved||
   (await bookingEngine.ChangeAsync(owner.Id,true,bookBusiness.Id,second.BookingId!.Value,"accepted",null,default)).Outcome!=BookingOutcome.Saved||
   await providerSchedule.SaveAsync(owner.Id,bookBusiness.Id,editableSchedule with {SlotMinutes=60},default)!=BookingOutcome.Saved)
    throw new Exception("Owner approval failed after changing duration; existing appointments must be honored.");
if((await bookingEngine.ChangeAsync(loser,false,bookBusiness.Id,second.BookingId.Value,"rescheduled",new(bookingDate,new(11,0),new(12,0)),default)).Outcome!=BookingOutcome.Conflict||
   (await lifecycle.SetServiceActiveAsync(owner.Id,bookBusiness.Id,bookingService.Id,true,default)).Outcome!=BusinessOutcome.Saved)
    throw new Exception("Inactive service rescheduling or reactivation failed.");
if((await bookingEngine.ChangeAsync(loser,false,bookBusiness.Id,second.BookingId.Value,"rescheduled",new(bookingDate,new(11,0),new(12,0)),default)).Outcome!=BookingOutcome.Saved)
    throw new Exception("Customer reschedule failed.");
if((await bookingEngine.ChangeAsync(third.Id,false,bookBusiness.Id,second.BookingId.Value,"cancelled",null,default)).Outcome!=BookingOutcome.NotFound)
    throw new Exception("Other customer altered booking.");
if((await bookingEngine.ChangeAsync(loser,false,bookBusiness.Id,second.BookingId.Value,"cancelled",null,default)).Outcome!=BookingOutcome.Saved)
    throw new Exception("Customer cancelled booking.");
if(await db.BookingEvents.CountAsync(e=>e.BookingId==second.BookingId)!=4)throw new Exception("Missing booking audit events.");
if(BookingCapacity.Peak(new[]{(new TimeOnly(9,0),new TimeOnly(10,0)),(new TimeOnly(10,0),new TimeOnly(11,0)),(new TimeOnly(9,30),new TimeOnly(10,30))})!=2)
    throw new Exception("Capacity sweep violated interval boundaries.");
Console.WriteLine("Booking concurrency, configurable capacity, cross-business customer conflicts, working hours, adjacency, transitions and audit checks passed.");
// Dedicated service-duration fixture retains a 30-minute start grid while a service occupies 45 minutes.
var durationBusiness=new Business{Id=Guid.NewGuid(),OwnerAccountId=owner.Id,Name="Service duration fixture",CreatedUtc=now,CategoryId=cat.Id,BookingSlotMinutes=30};
var durationService=new BusinessService{Id=Guid.NewGuid(),BusinessId=durationBusiness.Id,CategoryId=cat.Id,Name="45-minute service",IntervalDays=30,DurationMinutes=45};
var durationDate=bookingDate.AddDays(3);
db.AddRange(durationBusiness,durationService,new WorkInterval{Id=Guid.NewGuid(),BusinessId=durationBusiness.Id,Weekday=((int)durationDate.DayOfWeek+1)%7,Ordinal=1,Start=new(9,0),End=new(12,0)},
    new CustomerRelationship{Id=Guid.NewGuid(),BusinessId=durationBusiness.Id,CustomerAccountId=customer.Id,Mobile=customer.Mobile,DisplayName=customer.DisplayName,ConsentState="granted",ConsentedUtc=now,CreatedUtc=now},
    new CustomerRelationship{Id=Guid.NewGuid(),BusinessId=durationBusiness.Id,CustomerAccountId=registered.Id,Mobile=registered.Mobile,DisplayName=registered.DisplayName,ConsentState="granted",ConsentedUtc=now,CreatedUtc=now});
await db.SaveChangesAsync();
var durationSlots=await bookingEngine.AvailabilityAsync(customer.Id,durationBusiness.Id,durationDate,null,default,true,durationService.Id);
if(durationSlots is null||!durationSlots.Contains(new AvailableBookingInterval("09:00","09:45"))||
   !durationSlots.Contains(new AvailableBookingInterval("09:30","10:15"))||
   (await Compete(customer.Id,durationBusiness.Id,durationService.Id,new(durationDate,new(9,0),new(9,30)))).Outcome!=BookingOutcome.Conflict)
    throw new Exception("Service-specific duration/booking step mismatch.");
var durationRace=await Task.WhenAll(Compete(customer.Id,durationBusiness.Id,durationService.Id,new(durationDate,new(9,0),new(9,45))),Compete(registered.Id,durationBusiness.Id,durationService.Id,new(durationDate,new(9,0),new(9,45))));
if(durationRace.Count(r=>r.Outcome==BookingOutcome.Saved)!=1||durationRace.Count(r=>r.Outcome==BookingOutcome.Conflict)!=1)
    throw new Exception("Duration-specific capacity-one race failed.");
var durationLoser=durationRace[0].Outcome==BookingOutcome.Saved?registered.Id:customer.Id;
var remainingDurationSlots=await bookingEngine.AvailabilityAsync(durationLoser,durationBusiness.Id,durationDate,null,default,true,durationService.Id);
if(remainingDurationSlots is null||remainingDurationSlots.Any(r=>r.Start is "09:00" or "09:30"))
    throw new Exception("Occupied duration-specific slots returned as available.");
var durationWon=durationRace.Single(r=>r.Outcome==BookingOutcome.Saved).BookingId!.Value;
if((await lifecycle.EditServiceAsync(owner.Id,durationBusiness.Id,durationService.Id,durationService.Name,30,default,60)).Outcome!=BusinessOutcome.Saved||
   (await bookingEngine.ChangeAsync(owner.Id,true,durationBusiness.Id,durationWon,"accepted",null,default)).Outcome!=BookingOutcome.Saved||
   (await db.Bookings.AsNoTracking().SingleAsync(b=>b.Id==durationWon)).End!=new TimeOnly(9,45))
    throw new Exception("Changing offer duration altered an existing booking.");
Console.WriteLine("Service-specific duration, independent grid, overlapping pending capacity and unchanged historical booking passed.");

var scheduler = new BusinessSchedule(db,scope,clock);
var oldSchedule = await scheduler.ReadAsync(owner.Id,bookBusiness.Id,default)??throw new Exception("Schedule missing.");
if(await scheduler.SaveAsync(owner.Id,bookBusiness.Id,oldSchedule with {Holidays=[bookingDate]},default)!=BookingOutcome.Conflict)
    throw new Exception("Holiday stranded active appointment.");
if(await scheduler.SaveAsync(customer.Id,bookBusiness.Id,oldSchedule,default)!=BookingOutcome.NotFound)
    throw new Exception("Customer changed business schedule.");
var additional=bookingDate.AddDays(7);
var scheduleWithHoliday=oldSchedule with {Holidays=[additional]};
if(await scheduler.SaveAsync(owner.Id,bookBusiness.Id,scheduleWithHoliday,default)!=BookingOutcome.Saved ||
    (await Compete(third.Id,bookBusiness.Id,bookingService.Id,new(additional,new(9,0),new(10,0)))).Outcome!=BookingOutcome.Conflict)
    throw new Exception("Holiday did not block booking.");
if(await scheduler.SaveAsync(owner.Id,bookBusiness.Id,oldSchedule,default)!=BookingOutcome.Saved||
    !await db.Holidays.AnyAsync(h=>h.BusinessId==bookBusiness.Id&&h.Date==additional&&!h.IsActive))
    throw new Exception("Holiday removal deleted history.");
if((await Compete(third.Id,bookBusiness.Id,bookingService.Id,new(additional,new(9,0),new(10,0)))).Outcome!=BookingOutcome.Saved)
    throw new Exception("Inactive holiday still blocks booking.");
Console.WriteLine("Schedule ownership, booking-preserving updates and non-destructive holiday lifecycle passed.");
var checkIns=new CheckInTokens(db,scope,clock);
var oldCode=await checkIns.IssueAsync(customer.Id,bookBusiness.Id,default)??throw new Exception("No check-in token");
var rotated=await checkIns.IssueAsync(customer.Id,bookBusiness.Id,default)??throw new Exception("No rotated token");
if(await checkIns.RedeemAsync(owner.Id,bookBusiness.Id,oldCode.Code,default)!=null)throw new Exception("Rotated code accepted");
if(await checkIns.RedeemAsync(owner.Id,crossBusiness.Id,rotated.Code,default)!=null)throw new Exception("Wrong business QR accepted");
if(await checkIns.RedeemAsync(customer.Id,bookBusiness.Id,rotated.Code,default)!=null)throw new Exception("Wrong role QR accepted");
var redeemed=await Task.WhenAll(Enumerable.Range(0,8).Select(async _=>{
    await using var separate=new OperationsDbContext(OperationsDbContext.Configure(new(),connection).Options);
    return await new CheckInTokens(separate,new TenantScope(separate),clock).RedeemAsync(owner.Id,bookBusiness.Id,rotated.Code,default);
}));
if(redeemed.Count(r=>r!=null)!=1)throw new Exception("Concurrent QR replay accepted");
var storedQr=await db.CustomerCheckIns.AsNoTracking().SingleAsync(r=>r.Id==redeemed.OfType<CheckInReceipt>().Single().Id);
if(storedQr.TokenDigest==rotated.Code||storedQr.TokenDigest.Length!=64||storedQr.RedeemedByAccountId!=owner.Id)
    throw new Exception("QR digest or audit persistence invalid");
var expiringQr=await checkIns.IssueAsync(customer.Id,bookBusiness.Id,default)??throw new Exception("No expiring QR");
clock.Now+=TimeSpan.FromMinutes(2);
if(await checkIns.RedeemAsync(owner.Id,bookBusiness.Id,expiringQr.Code,default)!=null)throw new Exception("Expired QR accepted");
if(await checkIns.IssueAsync(customer.Id,b1.Id,default)!=null)throw new Exception("Revoked consent QR issued");
Console.WriteLine("QR rotation, digest-only storage, tenant, role, atomic redemption, expiry and revoked consent checks passed.");
var admin=new Account{Id=Guid.NewGuid(),Mobile="+989000000077",DisplayName="Synthetic administrator",CreatedUtc=now};
db.AddRange(admin,new AccountRole{AccountId=admin.Id,Role="admin"});await db.SaveChangesAsync();
var subscriptions=new Subscriptions(db,scope,clock);
if((await subscriptions.SavePlanAsync(owner.Id,null,new("Forbidden",30,100,true),default)).Outcome!=SubscriptionOutcome.NotFound)throw new Exception("Provider modified plans.");
var plan=(await subscriptions.SavePlanAsync(admin.Id,null,new("Synthetic plan",30,1000,true),default)).Id??throw new Exception("Plan not created.");
var requestId=Guid.NewGuid();
var grants=await Task.WhenAll(Enumerable.Range(0,6).Select(async _=>{
    await using var separate=new OperationsDbContext(OperationsDbContext.Configure(new(),connection).Options);
    return await new Subscriptions(separate,new TenantScope(separate),clock).GrantAsync(admin.Id,bookBusiness.Id,plan,requestId,default);
}));
if(grants.Any(r=>r.Outcome!=SubscriptionOutcome.Saved)||grants.Select(r=>r.Id).Distinct().Count()!=1)throw new Exception("Duplicate entitlement on idempotent retry.");
var history=await subscriptions.HistoryAsync(owner.Id,bookBusiness.Id,false,default)??throw new Exception("Owner cannot see entitlement.");
var original=history.Single();
if(original.State!="active"||original.PriceRial!=1000||original.EndsUtc-original.StartsUtc!=TimeSpan.FromDays(30))throw new Exception("Invalid entitlement dates.");
if((await subscriptions.SavePlanAsync(admin.Id,plan,new("Updated plan",60,2000,true),default)).Outcome!=SubscriptionOutcome.Saved)throw new Exception("Plan edit failed.");
var extended=await subscriptions.GrantAsync(admin.Id,bookBusiness.Id,plan,Guid.NewGuid(),default);
history=await subscriptions.HistoryAsync(owner.Id,bookBusiness.Id,false,default)??throw new Exception("History unavailable.");
var next=history.Single(s=>s.Id==extended.Id);original=history.Single(s=>s.Id==original.Id);
if(next.StartsUtc!=original.EndsUtc||next.EndsUtc-next.StartsUtc!=TimeSpan.FromDays(60)||original.PriceRial!=1000||next.PriceRial!=2000||next.State!="scheduled")
    throw new Exception("Plan snapshot/renewal failed.");
if(await subscriptions.HistoryAsync(customer.Id,bookBusiness.Id,false,default)!=null)throw new Exception("Cross-role subscription history.");
clock.Now=original.EndsUtc;
history=await subscriptions.HistoryAsync(owner.Id,bookBusiness.Id,false,default)??throw new Exception("History unavailable.");
if(history.Single(s=>s.Id==original.Id).State!="expired"||history.Single(s=>s.Id==next.Id).State!="active")throw new Exception("Subscription boundary failed.");
Console.WriteLine("Configurable plans, concurrent idempotent grants, snapshot renewal, expiry and access boundary passed.");
var wallet=new SmsWallet(db,scope,clock);
if((await wallet.CreditVerifiedPaymentAsync(Guid.NewGuid(),default)).Outcome!=WalletOutcome.NotFound)throw new Exception("Unverified credit allowed.");
if((await wallet.DebitAsync(bookBusiness.Id,Guid.NewGuid(),1,default)).Outcome!=WalletOutcome.Insufficient)throw new Exception("Negative balance allowed.");
var verifiedPayment=new VerifiedWalletPayment {Id=Guid.NewGuid(),BusinessId=bookBusiness.Id,Gateway="synthetic-verifier",Reference="fixture-payment",AmountRial=1000,VerifiedUtc=clock.Now};
db.VerifiedWalletPayments.Add(verifiedPayment);await db.SaveChangesAsync();
var credits=await Task.WhenAll(Enumerable.Range(0,8).Select(async _=>{
    await using var separate=new OperationsDbContext(OperationsDbContext.Configure(new(),connection).Options);
    return await new SmsWallet(separate,new TenantScope(separate),clock).CreditVerifiedPaymentAsync(verifiedPayment.Id,default);
}));
if(credits.Any(c=>c.Outcome!=WalletOutcome.Saved)||await db.SmsWalletEntries.CountAsync(x=>x.BusinessId==bookBusiness.Id)!=1)throw new Exception("Duplicate credit.");
var debits=await Task.WhenAll(Enumerable.Range(0,8).Select(async _=>{
    await using var separate=new OperationsDbContext(OperationsDbContext.Configure(new(),connection).Options);
    return await new SmsWallet(separate,new TenantScope(separate),clock).DebitAsync(bookBusiness.Id,Guid.NewGuid(),300,default);
}));
if(debits.Count(d=>d.Outcome==WalletOutcome.Saved)!=3||debits.Count(d=>d.Outcome==WalletOutcome.Insufficient)!=5)throw new Exception("Wallet spend race.");
var view=await wallet.ReadAsync(owner.Id,bookBusiness.Id,false,1,50,default)??throw new Exception("Wallet unavailable.");
if(view.BalanceRial!="100"||view.Entries.Count!=4||await wallet.ReadAsync(customer.Id,bookBusiness.Id,false,1,50,default)!=null)throw new Exception("Ledger balance or role invalid.");
if((await wallet.DebitAsync(bookBusiness.Id,verifiedPayment.Id,1,default)).Outcome!=WalletOutcome.Conflict)throw new Exception("Conflicting idempotent source accepted.");
Console.WriteLine("Verified-only wallet credits, idempotency, concurrent spend, nonnegative balance and owner scope passed.");
var consentBusiness=new Business{Id=Guid.NewGuid(),OwnerAccountId=owner.Id,Name="Consent fixture",CreatedUtc=now};
db.Businesses.Add(consentBusiness);await db.SaveChangesAsync();
var consent=new CustomerConsent(db,scope,clock);
var requested=await consent.RequestAsync(owner.Id,consentBusiness.Id,customer.Mobile,default);
if(requested.Outcome!=ConsentOutcome.Saved||requested.RelationshipId==null)throw new Exception("Consent request not stored.");
var repeated=await consent.RequestAsync(owner.Id,consentBusiness.Id,customer.Mobile,default);
if(requested.RelationshipId!=repeated.RelationshipId)throw new Exception("Duplicate consent request.");
var pendingRow=await db.CustomerRelationships.AsNoTracking().SingleAsync(r=>r.Id==requested.RelationshipId);
if(pendingRow.CustomerAccountId!=null||pendingRow.DisplayName!=""||await scope.ProviderCustomers(owner.Id,consentBusiness.Id).AnyAsync())throw new Exception("Pending request leaked private profile.");
if((await consent.CustomerRequestsAsync(customer.Id,default)).All(r=>r.RelationshipId!=requested.RelationshipId)||
   (await consent.CustomerRequestsAsync(registered.Id,default)).Any(r=>r.RelationshipId==requested.RelationshipId))throw new Exception("Incorrect customer inbox.");
if((await consent.DecideAsync(registered.Id,requested.RelationshipId.Value,"granted",default)).Outcome!=ConsentOutcome.NotFound)throw new Exception("Foreign consent decision accepted.");
if((await consent.DecideAsync(customer.Id,requested.RelationshipId.Value,"granted",default)).Outcome!=ConsentOutcome.Saved||
    !await scope.ProviderCustomers(owner.Id,consentBusiness.Id).AnyAsync())throw new Exception("Accepted consent not applied.");
if((await consent.DecideAsync(customer.Id,requested.RelationshipId.Value,"revoked",default)).Outcome!=ConsentOutcome.Saved||
    await scope.ProviderCustomers(owner.Id,consentBusiness.Id).AnyAsync())throw new Exception("Revoked data remained visible.");
if((await consent.RequestAsync(owner.Id,consentBusiness.Id,customer.Mobile,default)).Outcome!=ConsentOutcome.Conflict)throw new Exception("Provider reopened revoked consent.");
if(await db.ConsentEvents.CountAsync(e=>e.CustomerRelationshipId==requested.RelationshipId)!=3)throw new Exception("Consent audit missing.");
var membershipSource=$"relationship:{requested.RelationshipId.Value:N}:";
var membershipNotices=await db.Notifications.AsNoTracking().Where(n=>n.SourceKey.StartsWith(membershipSource)).ToListAsync();
if(membershipNotices.Count!=4||
   membershipNotices.Count(n=>n.RecipientAccountId==owner.Id&&n.Kind=="relationship_granted")==0||
   membershipNotices.Count(n=>n.RecipientAccountId==owner.Id&&n.Kind=="relationship_revoked")==0||
   membershipNotices.Count(n=>n.RecipientAccountId==customer.Id&&n.Kind=="relationship_customer_granted")==0||
   membershipNotices.Count(n=>n.RecipientAccountId==customer.Id&&n.Kind=="relationship_customer_revoked")==0||
   membershipNotices.Any(n=>n.Message.Contains(customer.Mobile)))
    throw new Exception("Membership notifications missing, duplicate or unmasked.");
if((await consent.DecideAsync(customer.Id,requested.RelationshipId.Value,"revoked",default)).Outcome!=ConsentOutcome.Saved||
   await db.Notifications.CountAsync(n=>n.SourceKey.StartsWith(membershipSource))!=4)
    throw new Exception("Idempotent consent decision duplicated notices.");

var rejected=await consent.RequestAsync(owner.Id,consentBusiness.Id,registered.Mobile,default);
if((await consent.DecideAsync(registered.Id,rejected.RelationshipId!.Value,"rejected",default)).Outcome!=ConsentOutcome.Saved||
   (await consent.RequestAsync(owner.Id,consentBusiness.Id,registered.Mobile,default)).Outcome!=ConsentOutcome.Conflict)
   throw new Exception("Rejected consent reopened.");
const string futureMobile="+989000000088";
var unknownRequest=await consent.RequestAsync(owner.Id,consentBusiness.Id,futureMobile,default);
var newlyRegistered=await new CustomerAccounts(db,clock).RegisterVerifiedAsync(futureMobile,"Synthetic new",default);
if((await consent.CustomerRequestsAsync(newlyRegistered,default)).All(r=>r.RelationshipId!=unknownRequest.RelationshipId))throw new Exception("Pre-registration consent request lost.");
Console.WriteLine("Consent pending privacy, duplicate requests, account ownership, grant, reject, revoke and pre-registration request checks passed.");

var publicStore=new Business{Id=Guid.NewGuid(),OwnerAccountId=owner.Id,CategoryId=cat.Id,Name="Synthetic public store",CreatedUtc=now};
db.Businesses.Add(publicStore);await db.SaveChangesAsync();
var discovery=new BusinessDiscoveryQueries(scope);
var publicProfile=await discovery.ProfileAsync(customer.Id,publicStore.Id,default);
if(publicProfile is not {IsMember:false,HasPhoto:false,MembershipState:null})throw new Exception("Public profile privacy failed.");
if((await consent.RequestByCustomerAsync(owner.Id,publicStore.Id,default)).Outcome!=ConsentOutcome.Conflict)throw new Exception("Owner self membership accepted.");
var selfRequests=await Task.WhenAll(Enumerable.Range(0,5).Select(async _=>{
    await using var separate=new OperationsDbContext(OperationsDbContext.Configure(new(),connection).Options);
    return await new CustomerConsent(separate,new TenantScope(separate),clock).RequestByCustomerAsync(customer.Id,publicStore.Id,default);
}));
if(selfRequests.Any(r=>r.Outcome!=ConsentOutcome.Saved)||selfRequests.Select(r=>r.RelationshipId).Distinct().Count()!=1||
   selfRequests.Count(r=>r.Change==new ConsentChange(customer.Id,owner.Id))!=1||selfRequests.Count(r=>r.Change is null)!=4)
    throw new Exception("Duplicate customer membership or invalid committed recipient pair.");
var selfId=selfRequests[0].RelationshipId!.Value;
if((await discovery.ProfileAsync(customer.Id,publicStore.Id,default)) is not {IsMember:false,MembershipState:"pending",Direction:"customer"}||
   (await discovery.ProfileAsync(registered.Id,publicStore.Id,default)) is not {MembershipState:null}||
   await scope.ProviderCustomers(owner.Id,publicStore.Id).AnyAsync())throw new Exception("Pending customer-origin request leaked membership.");
if((await consent.DecideAsync(customer.Id,selfId,"granted",default)).Outcome!=ConsentOutcome.Conflict||
   (await consent.DecideByProviderAsync(registered.Id,publicStore.Id,selfId,"granted",default)).Outcome!=ConsentOutcome.NotFound||
   (await consent.DecideByProviderAsync(owner.Id,b1.Id,selfId,"granted",default)).Outcome!=ConsentOutcome.NotFound)
    throw new Exception("Wrong actor or business approved customer membership.");
if(await db.Notifications.CountAsync(n=>n.SourceKey==$"relationship:{selfId:N}:provider:request")!=1)throw new Exception("Provider request notice absent or duplicated.");
var providerGrant=await consent.DecideByProviderAsync(owner.Id,publicStore.Id,selfId,"granted",default);
var providerReplay=await consent.DecideByProviderAsync(owner.Id,publicStore.Id,selfId,"granted",default);
if(providerGrant.Outcome!=ConsentOutcome.Saved||providerGrant.Change!=new ConsentChange(customer.Id,owner.Id)||
   providerReplay.Outcome!=ConsentOutcome.Saved||providerReplay.Change is not null||
   !await scope.ProviderCustomers(owner.Id,publicStore.Id).AnyAsync())throw new Exception("Owner grant did not activate membership or replay emitted an event.");
if(await db.Notifications.CountAsync(n=>n.SourceKey==$"relationship:{selfId:N}:customer:granted")!=1)throw new Exception("Customer decision notice absent or duplicated.");
if((await consent.DecideAsync(customer.Id,selfId,"revoked",default)).Outcome!=ConsentOutcome.Saved||
   (await consent.RequestByCustomerAsync(customer.Id,publicStore.Id,default)).Outcome!=ConsentOutcome.Conflict||
   (await consent.DecideByProviderAsync(owner.Id,publicStore.Id,selfId,"granted",default)).Outcome!=ConsentOutcome.Conflict||
   await scope.ProviderCustomers(owner.Id,publicStore.Id).AnyAsync())throw new Exception("Revoked membership re-enabled.");
var providerInitiated=await consent.RequestAsync(owner.Id,publicStore.Id,registered.Mobile,default);
if((await consent.RequestByCustomerAsync(registered.Id,publicStore.Id,default)).RelationshipId!=providerInitiated.RelationshipId||
   (await consent.DecideByProviderAsync(owner.Id,publicStore.Id,providerInitiated.RelationshipId!.Value,"granted",default)).Outcome!=ConsentOutcome.Conflict)
    throw new Exception("Repeated customer request changed provider invitation direction.");
// Use a different verified customer to exercise the customer-request rejection path.
var selfReject=await consent.RequestByCustomerAsync(newlyRegistered,publicStore.Id,default);
if((await consent.DecideByProviderAsync(owner.Id,publicStore.Id,selfReject.RelationshipId!.Value,"rejected",default)).Outcome!=ConsentOutcome.Saved||
   (await consent.RequestByCustomerAsync(newlyRegistered,publicStore.Id,default)).Outcome!=ConsentOutcome.Conflict)throw new Exception("Rejected membership re-enabled.");
if(await db.ConsentEvents.CountAsync(e=>e.CustomerRelationshipId==selfId)!=3)throw new Exception("Customer-origin audit missing.");
Console.WriteLine("Public profile, customer request concurrency, exact provider decision scope, notice deduplication and revocation passed.");
var membershipQr=new MembershipInvitationTokens(db,scope,clock);
if(await membershipQr.IssueAsync(customer.Id,consentBusiness.Id,default) is not null)throw new Exception("Foreign provider issued membership QR.");
var expiredInvite=await membershipQr.IssueAsync(owner.Id,consentBusiness.Id,default)??throw new Exception("Membership QR not issued.");
clock.Now+=TimeSpan.FromMinutes(2);
if((await membershipQr.RedeemAsync(third.Id,expiredInvite.Code,default)).Outcome!=ConsentOutcome.NotFound)throw new Exception("Expired membership QR accepted.");
var oldInvite=await membershipQr.IssueAsync(owner.Id,consentBusiness.Id,default)??throw new Exception("Membership QR not issued.");
var currentInvite=await membershipQr.IssueAsync(owner.Id,consentBusiness.Id,default)??throw new Exception("Membership QR rotation failed.");
// The owner was deliberately registered as both customer and provider earlier.
// Use the admin-only actor to test missing customer role at the domain boundary.
if((await membershipQr.RedeemAsync(third.Id,oldInvite.Code,default)).Outcome!=ConsentOutcome.NotFound||
   (await membershipQr.RedeemAsync(admin.Id,currentInvite.Code,default)).Outcome!=ConsentOutcome.NotFound||
   (await membershipQr.RedeemAsync(third.Id,oldCode.Code,default)).Outcome!=ConsentOutcome.NotFound)
    throw new Exception("Old, foreign role or wrong QR purpose accepted.");
if((await membershipQr.RedeemAsync(customer.Id,currentInvite.Code,default)).Outcome!=ConsentOutcome.Conflict||
   (await membershipQr.RedeemAsync(registered.Id,currentInvite.Code,default)).Outcome!=ConsentOutcome.Conflict)
    throw new Exception("Previously revoked/rejected consent reopened.");
var qrScans=await Task.WhenAll(Enumerable.Range(0,8).Select(async _=>{
    await using var separate=new OperationsDbContext(OperationsDbContext.Configure(new(),connection).Options);
    return await new MembershipInvitationTokens(separate,new TenantScope(separate),clock).RedeemAsync(third.Id,currentInvite.Code,default);
}));
if(qrScans.Count(r=>r.Outcome==ConsentOutcome.Saved)!=1||qrScans.Count(r=>r.Outcome==ConsentOutcome.NotFound)!=7)throw new Exception("Concurrent membership scan replay accepted.");
var qrRelationshipId=qrScans.Single(r=>r.Outcome==ConsentOutcome.Saved).RelationshipId!.Value;
var qrPending=await db.CustomerRelationships.AsNoTracking().SingleAsync(r=>r.Id==qrRelationshipId);
var qrStored=await db.MembershipInvitations.AsNoTracking().SingleAsync(r=>r.RedeemedRelationshipId==qrRelationshipId);
if(qrPending.BusinessId!=consentBusiness.Id||qrPending.Mobile!=third.Mobile||qrPending.ConsentState!="pending"||qrPending.CustomerAccountId!=null||qrPending.DisplayName!=""||
   qrStored.TokenDigest==currentInvite.Code||qrStored.TokenDigest.Length!=64||qrStored.RedeemedByAccountId!=third.Id||qrStored.ProviderAccountId!=owner.Id||
   await scope.ProviderCustomers(owner.Id,consentBusiness.Id).AnyAsync(r=>r.Id==qrRelationshipId))
    throw new Exception("Membership scan did not preserve pending privacy and digest audit.");
if((await consent.DecideAsync(customer.Id,qrRelationshipId,"granted",default)).Outcome!=ConsentOutcome.NotFound||
   (await consent.DecideAsync(third.Id,qrRelationshipId,"granted",default)).Outcome!=ConsentOutcome.Saved||
   !await scope.ProviderCustomers(owner.Id,consentBusiness.Id).AnyAsync(r=>r.Id==qrRelationshipId)||
   (await consent.DecideAsync(third.Id,qrRelationshipId,"revoked",default)).Outcome!=ConsentOutcome.Saved)
    throw new Exception("Membership QR did not honor explicit actor consent.");
Console.WriteLine("Membership invitation QR: rotation, expiry, digest-only token, role/purpose, concurrent single use, pending privacy and explicit consent passed.");

var support=new SupportTickets(db,scope,clock);
var ticketRequest=Guid.NewGuid();
var ticket=await support.CreateAsync(customer.Id,"customer",null,ticketRequest,"Synthetic concern","Synthetic message",default);
if(ticket.Outcome!=TicketOutcome.Saved||ticket.Id==null)throw new Exception("Ticket not created.");
if((await support.CreateAsync(customer.Id,"customer",null,ticketRequest,"Synthetic concern","Synthetic message",default)).Id!=ticket.Id)
    throw new Exception("Ticket create not idempotent.");
if(await support.GetAsync(owner.Id,"provider",ticket.Id.Value,0,50,default)!=null||
  (await support.ReplyAsync(owner.Id,"provider",ticket.Id.Value,Guid.NewGuid(),"Foreign reply",default)).Outcome!=TicketOutcome.NotFound)
    throw new Exception("Direct customer-provider ticket access possible.");
var replyId=Guid.NewGuid();
var response=await support.ReplyAsync(admin.Id,"admin",ticket.Id.Value,replyId,"Central support response",default);
if(response.Outcome!=TicketOutcome.Saved||(await support.ReplyAsync(admin.Id,"admin",ticket.Id.Value,replyId,"Central support response",default)).Id!=response.Id)
    throw new Exception("Reply idempotency failed.");
var detail=await support.GetAsync(customer.Id,"customer",ticket.Id.Value,0,50,default);
if(detail?.Ticket.Status!="in_progress"||detail.Messages.Count!=2)throw new Exception("Ticket status/messages wrong.");
if((await support.ChangeStatusAsync(admin.Id,"admin",ticket.Id.Value,"resolved",default)).Outcome!=TicketOutcome.Saved||
  (await support.ChangeStatusAsync(customer.Id,"customer",ticket.Id.Value,"closed",default)).Outcome!=TicketOutcome.Saved||
  (await support.ReplyAsync(customer.Id,"customer",ticket.Id.Value,Guid.NewGuid(),"Late",default)).Outcome!=TicketOutcome.Conflict)
    throw new Exception("Ticket lifecycle failed.");
Console.WriteLine("Central support, requester/admin isolation, idempotent messages and closed-state transitions passed.");
clock.Now=now;
var reports=new AdminReports(db,clock);
var summary=await reports.SummaryAsync(admin.Id,default)??throw new Exception("Admin summary unavailable.");
if(summary.Customers!=await db.AccountRoles.CountAsync(r=>r.Role=="customer")||
   summary.Businesses!=await db.Businesses.CountAsync()||summary.Visits!=await db.Visits.CountAsync()||
   summary.Bookings!=await db.Bookings.CountAsync()||summary.Statuses.Sum(x=>x.Total)!=summary.Bookings||summary.Series.Count!=7)
    throw new Exception("Admin metrics do not reflect actual database.");
if(await reports.SummaryAsync(customer.Id,default)!=null||await reports.RowsAsync(owner.Id,"users",0,10,default)!=null)
    throw new Exception("Non-admin report access.");
var reportUsers=await reports.RowsAsync(admin.Id,"users",0,100,default)??throw new Exception("User report missing.");
if(reportUsers.Any(r=>!r.Detail.StartsWith("••••")||r.Detail.Length!=8))throw new Exception("Unmasked admin customer mobile.");
var reportVisits=await reports.RowsAsync(admin.Id,"visits",0,100,default)??throw new Exception("Visit report missing.");
if(reportVisits.Count!=summary.Visits)throw new Exception("Visit report incorrect.");
Console.WriteLine("Actual admin metrics, scoped records, masked customer identity and report role checks passed.");
var catalog=new AdminCatalog(db,clock);
if((await catalog.SaveCategoryAsync(owner.Id,null,"Unauthorized",default)).Outcome!=CatalogOutcome.NotFound)throw new Exception("Provider changed central catalog.");
var category=await catalog.SaveCategoryAsync(admin.Id,null,"Synthetic admin category",default,defaultIntervalDays:42);
if(category.Id==null)throw new Exception("Category not created.");
var child=await catalog.SaveCategoryAsync(admin.Id,null,"Synthetic admin child",default,category.Id,21,true);
if(child.Id is null||await catalog.SaveCategoryAsync(admin.Id,null,"Invalid grandchild",default,child.Id,21,true) is not {Outcome:CatalogOutcome.Invalid}||
   await catalog.SaveCategoryAsync(admin.Id,category.Id,"Synthetic admin category",default,child.Id,42,true) is not {Outcome:CatalogOutcome.Invalid}||
   await catalog.SaveCategoryAsync(admin.Id,null,"Invalid interval",default,defaultIntervalDays:0) is not {Outcome:CatalogOutcome.Invalid})
    throw new Exception("Category hierarchy or recurrence validation failed.");
var childView=(await catalog.CategoriesAsync(default)).Single(c=>c.Id==child.Id);
if(childView.ParentId!=category.Id||childView.DefaultIntervalDays!=21)throw new Exception("Category metadata missing.");
if((await catalog.SaveCategoryAsync(admin.Id,null,"Synthetic admin category",default)).Outcome!=CatalogOutcome.Conflict)throw new Exception("Duplicate category accepted.");
var field=await catalog.SaveFieldAsync(admin.Id,null,new FieldInput(category.Id.Value,"Synthetic field","select",true,["A","B"]),default);
if(field.Id==null)throw new Exception("Field not created.");
var revised=await catalog.SaveFieldAsync(admin.Id,field.Id,new FieldInput(category.Id.Value,"Synthetic field","select",false,["A","C"]),default);
if(revised.Id==null||revised.Id==field.Id)throw new Exception("Field was not versioned.");
var oldField=await db.FieldDefinitions.AsNoTracking().SingleAsync(f=>f.Id==field.Id);
var currentFields=await catalog.FieldsAsync(category.Id,default);
if(oldField.IsActive||!oldField.Required||!oldField.OptionsJson.Contains("B")||currentFields.Single().Version!=2||currentFields.Single().Required)
    throw new Exception("Field version history lost.");
var platformSettings=new PlatformReminderUseCases(new PlatformReminderSettings(db),clock);
if(await platformSettings.SaveAsync(admin.Id,4,default)!=SettingsOutcome.Saved||await platformSettings.DefaultLeadDaysAsync(default)!=4)throw new Exception("Reminder setting failed.");
if(await platformSettings.SaveAsync(owner.Id,6,default)!=SettingsOutcome.NotFound)throw new Exception("Provider changed platform settings.");
if((await catalog.UpdateServiceAsync(admin.Id,bookingService.Id,"Updated service",45,default)).Outcome!=CatalogOutcome.Saved||
   (await db.BusinessServices.AsNoTracking().SingleAsync(s=>s.Id==bookingService.Id)).IntervalDays!=45)throw new Exception("Service edit failed.");
Console.WriteLine("Central admin catalog, field version history, service interval and configured reminder default checks passed.");
var newProvider=await new CustomerAccounts(db,clock).RegisterProviderVerifiedAsync("+989000000090","Synthetic new provider",default);
if(!await db.AccountRoles.AnyAsync(r=>r.AccountId==newProvider&&r.Role=="provider")||
   await db.AccountRoles.AnyAsync(r=>r.AccountId==newProvider&&r.Role=="admin"))throw new Exception("Provider registration role invalid.");
var providerBusinesses=new ProviderBusinesses(db,scope,clock);
var profileRequest=Guid.NewGuid();
var input=new ProfileInput(null,profileRequest,"Synthetic","Provider","Synthetic registered store","Tehran","Tehran","Synthetic address",35.7,51.4);
var profile=await providerBusinesses.SaveProfileAsync(newProvider,input,default);
if(profile.Id==null||(await providerBusinesses.SaveProfileAsync(newProvider,input,default)).Id!=profile.Id)
    throw new Exception("Business create idempotency failed.");
if((await providerBusinesses.SaveProfileAsync(owner.Id,input with {Id=profile.Id},default)).Outcome!=BusinessOutcome.NotFound)throw new Exception("Foreign business modified.");
if(await providerBusinesses.CategoryAsync(newProvider,profile.Id.Value,category.Id!.Value,default)!=BusinessOutcome.Saved)throw new Exception("Business category not stored.");
var newService=await providerBusinesses.AddServiceAsync(newProvider,profile.Id.Value,category.Id.Value,"Synthetic service registration",60,default);
if(newService.Id==null||(await providerBusinesses.AddServiceAsync(newProvider,profile.Id.Value,category.Id.Value,"Synthetic service registration",60,default)).Id!=newService.Id)
    throw new Exception("Provider service create idempotency failed.");
var defaultService=await providerBusinesses.AddServiceAsync(newProvider,profile.Id.Value,category.Id.Value,"Synthetic default service",null,default);
if(defaultService.Id is null||(await db.BusinessServices.AsNoTracking().SingleAsync(s=>s.Id==defaultService.Id)).IntervalDays!=42)
    throw new Exception("Configured category default not used.");
if(await catalog.SaveCategoryAsync(admin.Id,category.Id,"Synthetic admin category",default,defaultIntervalDays:90,updateDetails:true) is not {Outcome:CatalogOutcome.Saved}||
    (await providerBusinesses.AddServiceAsync(newProvider,profile.Id.Value,category.Id.Value,"Synthetic default service",null,default)).Id!=defaultService.Id||
    (await db.BusinessServices.AsNoTracking().SingleAsync(s=>s.Id==defaultService.Id)).IntervalDays!=42)
    throw new Exception("Existing service changed when default revised.");
if(await providerBusinesses.CategoryAsync(newProvider,profile.Id.Value,cat.Id,default)!=BusinessOutcome.Conflict)throw new Exception("Category change stranded active service.");
var readProfile=await providerBusinesses.ProfileAsync(newProvider,profile.Id.Value,default);
if(readProfile?.CategoryId!=category.Id||readProfile.FirstName!="Synthetic")throw new Exception("Business profile persistence failed.");
Console.WriteLine("Provider registration, scoped business profile, category and service creation checks passed.");
var link=await consent.RequestAsync(newProvider,profile.Id.Value,customer.Mobile,default);
if(link.RelationshipId==null||(await consent.DecideAsync(customer.Id,link.RelationshipId.Value,"granted",default)).Outcome!=ConsentOutcome.Saved)throw new Exception("Visit consent fixture missing");
var requiredField=await catalog.SaveFieldAsync(admin.Id,null,new FieldInput(category.Id.Value,"Synthetic number","number",true,[]),default);
if(requiredField.Id==null)throw new Exception("Required field fixture missing");
var ownFields=providerBusinesses;
var optional=await ownFields.AddFieldAsync(newProvider,profile.Id.Value,newService.Id!.Value,new("Synthetic optional own","select",["A","B"]),default);
var secondOptional=await ownFields.AddFieldAsync(newProvider,profile.Id.Value,defaultService.Id!.Value,new("Synthetic optional own","text",[]),default);
if(optional.Id==null||secondOptional.Id==null)throw new Exception("Own service field creation failed");
if((await ownFields.AddFieldAsync(newProvider,profile.Id.Value,newService.Id.Value,new("Synthetic number","text",[]),default)).Outcome!=BusinessOutcome.Conflict||
   (await ownFields.AddFieldAsync(newProvider,profile.Id.Value,newService.Id.Value,new("Synthetic optional own","text",[]),default)).Outcome!=BusinessOutcome.Conflict||
   (await ownFields.AddFieldAsync(newProvider,profile.Id.Value,newService.Id.Value,new("Invalid options","select",["A"]),default)).Outcome!=BusinessOutcome.Invalid)
    throw new Exception("Duplicate inherited or invalid service field accepted");
if(await ownFields.ServiceFieldsAsync(owner.Id,profile.Id.Value,newService.Id.Value,default)!=null||
   (await ownFields.SetFieldActiveAsync(owner.Id,profile.Id.Value,newService.Id.Value,optional.Id.Value,false,default)).Outcome!=BusinessOutcome.NotFound||
   (await ownFields.SetFieldActiveAsync(newProvider,profile.Id.Value,newService.Id.Value,secondOptional.Id.Value,false,default)).Outcome!=BusinessOutcome.NotFound||
   (await ownFields.EditServiceAsync(owner.Id,profile.Id.Value,newService.Id.Value,"Foreign edit",1,default)).Outcome!=BusinessOutcome.NotFound)
    throw new Exception("Foreign service field or edit accepted");
var activeOwn=await ownFields.ActiveVisitFieldsAsync(newProvider,profile.Id.Value,default);
if(activeOwn is null||!activeOwn.Any(f=>f.Id==optional.Id&&f.ServiceId==newService.Id&&!f.Required)||
   !activeOwn.Any(f=>f.Id==secondOptional.Id&&f.ServiceId==defaultService.Id)|| (await catalog.FieldsAsync(category.Id,default)).Any(f=>f.Label=="Synthetic optional own"))
    throw new Exception("Service and central field scope mixed");
var providerVisits=new ProviderVisits(db,scope,clock);
var visitRequest=Guid.NewGuid();var visitDay=DateOnly.FromDateTime(clock.Now.UtcDateTime);
var visitInput=new ProductionVisitInput(null,visitRequest,link.RelationshipId.Value,newService.Id!.Value,visitDay,null,"Private visit note",[new(requiredField.Id.Value,"bad")]);
if((await providerVisits.SaveAsync(newProvider,profile.Id.Value,visitInput,default)).Outcome!=VisitOutcome.Invalid)throw new Exception("Invalid numeric field accepted.");
visitInput=visitInput with {Fields=[new(requiredField.Id.Value,"۱۲۳"),new(optional.Id.Value,"B")]};
if((await providerVisits.SaveAsync(newProvider,profile.Id.Value,visitInput with {Fields=[new(requiredField.Id.Value,"1"),new(secondOptional.Id.Value,"Forged")]},default)).Outcome!=VisitOutcome.Invalid||
   (await providerVisits.SaveAsync(newProvider,profile.Id.Value,visitInput with {Fields=[new(requiredField.Id.Value,"1"),new(optional.Id.Value,"invalid option")]},default)).Outcome!=VisitOutcome.Invalid)
    throw new Exception("Invalid or wrong-service field accepted");
var registeredVisit=await providerVisits.SaveAsync(newProvider,profile.Id.Value,visitInput,default);
if(registeredVisit.Id==null||(await providerVisits.SaveAsync(newProvider,profile.Id.Value,visitInput,default)).Id!=registeredVisit.Id)throw new Exception("Visit idempotency failed.");
await Reject(new ServiceVisitFieldValue{VisitId=registeredVisit.Id.Value,DefinitionId=secondOptional.Id.Value,BusinessServiceId=newService.Id.Value,Label="Wrong service",Type="text",Value="forged"},"cross-service optional snapshot");
if((await ownFields.EditServiceAsync(newProvider,profile.Id.Value,newService.Id.Value,"Synthetic service revised",75,default)).Outcome!=BusinessOutcome.Saved||
   (await ownFields.SetFieldActiveAsync(newProvider,profile.Id.Value,newService.Id.Value,optional.Id.Value,false,default)).Outcome!=BusinessOutcome.Saved)
    throw new Exception("Own service edit or archive failed");
if((await providerVisits.SaveAsync(newProvider,profile.Id.Value,visitInput,default)).Id!=registeredVisit.Id)throw new Exception("Replay lost immutable prior service-field snapshot");
if((await providerVisits.SaveAsync(owner.Id,profile.Id.Value,visitInput,default)).Outcome!=VisitOutcome.NotFound)throw new Exception("Foreign provider visit write.");
var changedField=await catalog.SaveFieldAsync(admin.Id,requiredField.Id,new FieldInput(category.Id.Value,"Synthetic number","number",false,[]),default);
if(changedField.Id==null)throw new Exception("Catalog revision failed");
var edited=await providerVisits.SaveAsync(newProvider,profile.Id.Value,visitInput with {Id=registeredVisit.Id,RequestId=null,NextDate=visitDay.AddDays(80),Fields=[new(requiredField.Id.Value,"456"),new(optional.Id.Value,"A")]},default);
if(edited.Outcome!=VisitOutcome.Saved)throw new Exception("Historic field snapshot edit failed.");
var providerHistory=await providerVisits.ProviderHistoryAsync(newProvider,profile.Id.Value,0,50,default);
var actual=providerHistory?.Single()??throw new Exception("Visit history missing");
if(actual.BaseDue!=visitDay.AddDays(60)||actual.NextDate!=visitDay.AddDays(80)||actual.Service!="Synthetic service registration"||actual.CustomFields.Single(f=>f.Id==requiredField.Id).Value!="456"||actual.CustomFields.Single(f=>f.Id==optional.Id).Value!="A"||actual.CustomFields.Any(f=>f.Id==changedField.Id))
    throw new Exception("Visit interval or versioned snapshots incorrect.");
var customerHistory=await providerVisits.CustomerHistoryAsync(customer.Id,profile.Id.Value,0,50,default);
if(customerHistory?.Single().CustomFields.Single(f=>f.Id==requiredField.Id).Value!="456"||customerHistory?.Single().CustomFields.Single(f=>f.Id==optional.Id).Value!="A")throw new Exception("Customer field history missing");
if(await providerVisits.CustomerHistoryAsync(registered.Id,profile.Id.Value,0,50,default)!=null)throw new Exception("Cross-customer history.");
Console.WriteLine("Production visit registration, numeric validation, immutable field version snapshots, idempotency and scoped history passed.");
var nextInput=visitInput with {RequestId=Guid.NewGuid(),Fields=[new(optional.Id.Value,"A")]};
if((await providerVisits.SaveAsync(newProvider,profile.Id.Value,nextInput,default)).Outcome!=VisitOutcome.Invalid)throw new Exception("Inactive field accepted in new visit");
var nextVisit=await providerVisits.SaveAsync(newProvider,profile.Id.Value,nextInput with {Fields=[]},default);
if(nextVisit.Id==null)throw new Exception("New visit after service edit failed");
var later=(await providerVisits.ProviderHistoryAsync(newProvider,profile.Id.Value,0,50,default))!.Single(v=>v.Id==nextVisit.Id);
if(later.Service!="Synthetic service revised"||later.BaseDue!=visitDay.AddDays(75)||later.CustomFields.Any(f=>f.Id==optional.Id))
    throw new Exception("New service interval or archived field not respected");
if((await ownFields.SetFieldActiveAsync(newProvider,profile.Id.Value,newService.Id.Value,optional.Id.Value,true,default)).Outcome!=BusinessOutcome.Saved)
    throw new Exception("Optional field reactivation failed");
var centralWins=await catalog.SaveFieldAsync(admin.Id,null,new FieldInput(category.Id.Value,"Synthetic optional own","text",false,[]),default);
if(centralWins.Id==null||(await ownFields.ActiveVisitFieldsAsync(newProvider,profile.Id.Value,default))!.Any(f=>f.Id==optional.Id)||
   !(await ownFields.ServiceFieldsAsync(newProvider,profile.Id.Value,newService.Id.Value,default))!.Single(f=>f.Id==optional.Id).IsShadowed)
    throw new Exception("Centrally defined field does not take precedence");
Console.WriteLine("Provider-owned service editing, optional field scope, immutable snapshots, cross-service FK and inherited-field precedence passed.");
// Isolated future booking slot; fill and then cancel to trigger a one-shot watch.
clock.Now=now;
var watchDate=date.AddDays(75);var weekday=((int)watchDate.DayOfWeek+1)%7;
var watchBusiness=new Business{Id=Guid.NewGuid(),OwnerAccountId=owner.Id,Name="Capacity alert fixture",CreatedUtc=now};
var watchService=new BusinessService{Id=Guid.NewGuid(),BusinessId=watchBusiness.Id,CategoryId=cat.Id,Name="Capacity alert service",IntervalDays=30};
db.AddRange(watchBusiness,watchService,new WorkInterval{Id=Guid.NewGuid(),BusinessId=watchBusiness.Id,Weekday=weekday,Ordinal=1,Start=new(9,0),End=new(12,0)},
    new CustomerRelationship{Id=Guid.NewGuid(),BusinessId=watchBusiness.Id,CustomerAccountId=customer.Id,Mobile=customer.Mobile,DisplayName=customer.DisplayName,ConsentState="granted",ConsentedUtc=now,CreatedUtc=now},
    new CustomerRelationship{Id=Guid.NewGuid(),BusinessId=watchBusiness.Id,CustomerAccountId=registered.Id,Mobile=registered.Mobile,DisplayName=registered.DisplayName,ConsentState="granted",ConsentedUtc=now,CreatedUtc=now});
await db.SaveChangesAsync();
var watchSlot=new BookingSlot(watchDate,new(9,0),new(10,0));
var reservation=await bookingEngine.CreateAsync(customer.Id,watchBusiness.Id,watchService.Id,watchSlot,default);
if(reservation.BookingId==null)throw new Exception("Capacity fixture booking missing.");
var alertService=new CapacityAlerts(db,scope,bookingEngine,clock);
var interest=await alertService.WatchAsync(registered.Id,watchBusiness.Id,watchService.Id,watchSlot,default);
if(interest.BookingId==null||(await alertService.WatchAsync(registered.Id,watchBusiness.Id,watchService.Id,watchSlot,default)).BookingId!=interest.BookingId)throw new Exception("Duplicate capacity watch.");
if(await alertService.GenerateAsync(default)!=0)throw new Exception("Alert sent for full slot.");
if((await bookingEngine.ChangeAsync(customer.Id,false,watchBusiness.Id,reservation.BookingId.Value,"cancelled",null,default)).Outcome!=BookingOutcome.Saved)throw new Exception("Capacity slot not released.");
if(await writes.SetReminderEnabledAsync(registered.Id,watchBusiness.Id,false,default)!=DueWriteResult.Saved||
    await alertService.GenerateAsync(default)!=0||
    (await alertService.ListAsync(registered.Id,watchBusiness.Id,default))?.Single().IsActive!=true||
    await writes.SetReminderEnabledAsync(registered.Id,watchBusiness.Id,true,default)!=DueWriteResult.Saved)
    throw new Exception("Mute should pause a capacity watch without deleting it; unmute resumes it.");
var watchSchedule=await providerSchedule.ReadAsync(owner.Id,watchBusiness.Id,default)??throw new Exception("Watch schedule missing.");
if(await providerSchedule.SaveAsync(owner.Id,watchBusiness.Id,watchSchedule with {SlotMinutes=45},default)!=BookingOutcome.Saved||
    await alertService.GenerateAsync(default)!=0||
    (await alertService.ListAsync(registered.Id,watchBusiness.Id,default))?.Single().IsActive!=true||
    await providerSchedule.SaveAsync(owner.Id,watchBusiness.Id,watchSchedule with {SlotMinutes=60},default)!=BookingOutcome.Saved)
    throw new Exception("A watch must not announce an interval that is no longer a bookable slot.");
var alerts=await Task.WhenAll(Enumerable.Range(0,6).Select(async _=>{
    await using var separate=new OperationsDbContext(OperationsDbContext.Configure(new(),connection).Options);
    var scoped=new TenantScope(separate);return await new CapacityAlerts(separate,scoped,new BookingEngine(separate,scoped,clock),clock).GenerateAsync(default);
}));
if(alerts.Sum()!=1||await db.Notifications.CountAsync(n=>n.Kind=="capacity_open"&&n.RecipientAccountId==registered.Id)!=1)throw new Exception("Capacity alert deduplication failed.");
if(await alertService.GenerateAsync(default)!=0)throw new Exception("Repeated capacity alert.");
Console.WriteLine("Capacity full/available, opt-in, concurrent one-shot alert and duplicate request checks passed.");
// More than one worker page with tied ProviderDue; each service has older history.
var watchRelation=await db.CustomerRelationships.AsNoTracking().SingleAsync(r=>r.BusinessId==watchBusiness.Id&&r.CustomerAccountId==customer.Id);
var dueToday=DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.Now,TimeZoneInfo.FindSystemTimeZoneById("Asia/Tehran")).DateTime);
var bulkIds=new HashSet<Guid>();
for(var n=0;n<125;n++)
{
    var bulkService=new BusinessService{Id=Guid.NewGuid(),BusinessId=watchBusiness.Id,CategoryId=cat.Id,Name="Synthetic performance service "+n,IntervalDays=30};
    var older=new ServiceVisit{Id=Guid.NewGuid(),BusinessId=watchBusiness.Id,CustomerRelationshipId=watchRelation.Id,BusinessServiceId=bulkService.Id,ServiceName=bulkService.Name,
        VisitedOn=dueToday.AddDays(-40),BaseDue=dueToday.AddDays(-10),ProviderDue=dueToday.AddDays(-10),CreatedUtc=now.AddDays(-1)};
    var latest=new ServiceVisit{Id=Guid.NewGuid(),BusinessId=watchBusiness.Id,CustomerRelationshipId=watchRelation.Id,BusinessServiceId=bulkService.Id,ServiceName=bulkService.Name,
        VisitedOn=dueToday.AddDays(-29),BaseDue=dueToday.AddDays(1),ProviderDue=dueToday.AddDays(1),CreatedUtc=now};
    bulkIds.Add(latest.Id);db.AddRange(bulkService,older,latest);
}
await db.SaveChangesAsync();
var timer=System.Diagnostics.Stopwatch.StartNew();
await new InternalReminderGenerator(db,recurring,scope,clock).GenerateAsync(default);
timer.Stop();
var bulkGenerated=await db.Notifications.AsNoTracking().Where(n=>n.BusinessId==watchBusiness.Id&&n.Kind=="recurring_due").Select(n=>n.SourceKey).ToListAsync();
if(bulkGenerated.Count!=125||bulkIds.Any(id=>!bulkGenerated.Any(key=>key.StartsWith("recurring:"+id.ToString("N")+":",StringComparison.Ordinal))))
    throw new Exception("Keyset worker failed to visit every latest obligation exactly once.");
if((await new InternalReminderGenerator(db,recurring,scope,clock).GenerateAsync(default))!=0)throw new Exception("Repeated worker pass produced duplicate reminders.");
Console.WriteLine($"Keyset reminder regression: {bulkGenerated.Count} of 125 latest obligations; first pass {timer.ElapsedMilliseconds} ms (isolated synthetic PostgreSQL).");
// Durable external SMS claims: no real transport or payment. Customer must explicitly opt in.
var smsNotifications=await db.Notifications.AsNoTracking().Where(n=>n.BusinessId==watchBusiness.Id&&n.Kind=="recurring_due").OrderBy(n=>n.Id).Take(3).ToListAsync();
var smsTariffs=new SmsTariffs(db,clock);
if(await smsTariffs.CurrentAsync(default)!=null||
    await smsTariffs.SaveAsync(owner.Id,"300",default)!=null||
    await smsTariffs.SaveAsync(admin.Id,"0",default)!=null||
    await smsTariffs.SaveAsync(admin.Id,"9223372036854775808",default)!=null)
    throw new Exception("Tariff must be explicit, valid and administrator-only.");
var smsOutbox=new SmsOutbox(db,bookingEngine,recurring,wallet,clock);
if(await smsOutbox.ClaimAsync(smsNotifications[0].Id,now.AddDays(-1),default)!=null)throw new Exception("SMS claimed without opt-in.");
var syntheticSmsReceipt=new VerifiedWalletPayment{Id=Guid.NewGuid(),BusinessId=watchBusiness.Id,Gateway="synthetic-verifier",Reference="fixture-sms-outbox",AmountRial=1000,VerifiedUtc=now};
db.VerifiedWalletPayments.Add(syntheticSmsReceipt);await db.SaveChangesAsync();
if((await wallet.CreditVerifiedPaymentAsync(syntheticSmsReceipt.Id,default)).Outcome!=WalletOutcome.Saved)throw new Exception("SMS fixture funding failed.");
if(await writes.SavePreferencesAsync(customer.Id,watchBusiness.Id,0,true,4,default,true)!=DueWriteResult.Saved||
    (await writes.PreferencesAsync(customer.Id,watchBusiness.Id,default))?.SmsEnabled!=true)throw new Exception("Explicit SMS opt-in missing.");
if(await writes.SetReminderEnabledAsync(customer.Id,watchBusiness.Id,false,default)!=DueWriteResult.Saved||
    (await writes.PreferencesAsync(customer.Id,watchBusiness.Id,default)) is not {Enabled:false,SmsEnabled:false,LeadDays:4}||
    await writes.SetReminderEnabledAsync(customer.Id,watchBusiness.Id,true,default)!=DueWriteResult.Saved||
    (await writes.PreferencesAsync(customer.Id,watchBusiness.Id,default)) is not {Enabled:true,SmsEnabled:false,LeadDays:4})
    throw new Exception("Mute/unmute must preserve lead interval and never restore SMS consent.");
if(await writes.SavePreferencesAsync(customer.Id,watchBusiness.Id,0,true,4,default,true)!=DueWriteResult.Saved)throw new Exception("Explicit SMS re-opt-in failed.");
if(await smsOutbox.ClaimAsync(smsNotifications[0].Id,now.AddDays(-1),default)!=null)throw new Exception("SMS claimed without tariff.");
if((await smsTariffs.SaveAsync(admin.Id,"300",default))?.AmountRial!="300"||
    (await smsTariffs.SaveAsync(admin.Id,"300",default))?.AmountRial!="300"||
    await db.SmsTariffRevisions.CountAsync()!=1)throw new Exception("Tariff revision must be idempotent.");
if(await smsOutbox.ClaimAsync(smsNotifications[0].Id,now.AddDays(1),default)!=null)throw new Exception("Pre-cutover notification claimed.");
var claims=await Task.WhenAll(Enumerable.Range(0,6).Select(async _=>{
    await using var separate=new OperationsDbContext(OperationsDbContext.Configure(new(),connection).Options);
    var scoped=new TenantScope(separate);var ledger=new SmsWallet(separate,scoped,clock);
    return await new SmsOutbox(separate,new BookingEngine(separate,scoped,clock),new RecurringDueQueries(separate,scoped),ledger,clock)
        .ClaimAsync(smsNotifications[0].Id,now.AddDays(-1),default);
}));
var claimed=claims.OfType<SmsClaim>().Single();
if(claimed.LocalId<=0)throw new Exception("Provider local ID not allocated.");
var held=await wallet.ReadAsync(owner.Id,watchBusiness.Id,false,1,50,default);
if(held?.BalanceRial!="1000"||held.AvailableRial!="700"||held.ReservedRial!="300"||
   (await wallet.DebitAsync(watchBusiness.Id,Guid.NewGuid(),701,default)).Outcome!=WalletOutcome.Insufficient)
    throw new Exception("Reserved funds spent.");
if((await smsTariffs.SaveAsync(admin.Id,"500",default))?.AmountRial!="500")throw new Exception("Tariff revision failed.");
var snapshot=await db.SmsDeliveries.AsNoTracking().SingleAsync(s=>s.Id==claimed.Id);
if(snapshot.ChargeRial!=300||snapshot.TariffRevisionId is null)throw new Exception("Existing claim lost original tariff snapshot.");
await smsOutbox.MarkUnknownAsync(claimed.Id,default);
if(await smsOutbox.ClaimAsync(smsNotifications[0].Id,now.AddDays(-1),default)!=null)throw new Exception("Uncertain message retried.");
if(await smsOutbox.AcceptAsync(claimed.Id,777,default)!=WalletOutcome.Saved||
   await smsOutbox.AcceptAsync(claimed.Id,777,default)!=WalletOutcome.Saved||
   await smsOutbox.AcceptAsync(claimed.Id,778,default)!=WalletOutcome.Conflict)throw new Exception("Acknowledgement settlement not idempotent.");
var settled=await wallet.ReadAsync(owner.Id,watchBusiness.Id,false,1,50,default);
if(settled?.BalanceRial!="700"||settled.AvailableRial!="700"||settled.ReservedRial!="0"||
    settled.Entries.Count!=2||settled.Deliveries.Single().State!="accepted")throw new Exception("Accepted SMS did not settle once.");
var secondSms=await smsOutbox.ClaimAsync(smsNotifications[1].Id,now.AddDays(-1),default)??throw new Exception("Second SMS claim missing.");
var secondSnapshot=await db.SmsDeliveries.AsNoTracking().SingleAsync(s=>s.Id==secondSms.Id);
if(secondSnapshot.ChargeRial!=500||secondSnapshot.TariffRevisionId==snapshot.TariffRevisionId)throw new Exception("New claim did not snapshot updated tariff.");
await smsOutbox.MarkUnknownAsync(secondSms.Id,default);
if((await wallet.DebitAsync(watchBusiness.Id,Guid.NewGuid(),201,default)).Outcome!=WalletOutcome.Insufficient)throw new Exception("Uncertain reservation released.");
if(await writes.SavePreferencesAsync(customer.Id,watchBusiness.Id,0,true,4,default,false)!=DueWriteResult.Saved||
    await smsOutbox.ClaimAsync(smsNotifications[2].Id,now.AddDays(-1),default)!=null)
    throw new Exception("SMS opt-out not honored.");
Console.WriteLine("SMS durable claim, explicit opt-in/cutover, concurrent reserve, unknown outcome hold and exactly-once settlement passed; no real messages.");
var interval=TimeSpan.FromMinutes(1);
if(await smsOutbox.ClaimStatusAsync(secondSms.Id,now.AddDays(-1),interval,default)!=null)throw new Exception("Fresh in-flight claim should not be queried.");
clock.Now=now.AddMinutes(3);
if(!(await smsOutbox.StatusCandidatesAsync(now.AddDays(-1),interval,default)).Contains(secondSms.Id)||
   (await smsOutbox.StatusCandidatesAsync(now.AddMinutes(1),interval,default)).Contains(secondSms.Id))
    throw new Exception("Recent status window/cutover incorrect.");
var statusClaims=await Task.WhenAll(Enumerable.Range(0,6).Select(async _=>{
    await using var separate=new OperationsDbContext(OperationsDbContext.Configure(new(),connection).Options);
    var scoped=new TenantScope(separate);var ledger=new SmsWallet(separate,scoped,clock);
    return await new SmsOutbox(separate,new BookingEngine(separate,scoped,clock),new RecurringDueQueries(separate,scoped),ledger,clock)
        .ClaimStatusAsync(secondSms.Id,now.AddDays(-1),interval,default);
}));
var statusClaim=statusClaims.OfType<SmsStatusClaim>().Single();
if(await smsOutbox.CompleteStatusAsync(statusClaim,new(statusClaim.LocalId+1,10,888),default)!=SmsReconciliationOutcome.Conflict||
   await smsOutbox.CompleteStatusAsync(statusClaim,new(statusClaim.LocalId,100,888),default)!=SmsReconciliationOutcome.Unconfirmed||
   await smsOutbox.CompleteStatusAsync(statusClaim,new(statusClaim.LocalId,10,888),default)!=SmsReconciliationOutcome.Conflict||
   await smsOutbox.ClaimStatusAsync(secondSms.Id,now.AddDays(-1),interval,default)!=null)
    throw new Exception("Mismatch/invalid lookup or duplicate completion accepted.");
var unresolved=await wallet.ReadAsync(owner.Id,watchBusiness.Id,false,1,50,default);
if(unresolved?.ReservedRial!="500"||unresolved.BalanceRial!="700"||unresolved.Deliveries.Single(d=>d.Id==secondSms.Id).LastStatusCode!=100)
    throw new Exception("Unconfirmed status released/deducted funds.");
var finance=new AdminFinancialReports(db,clock);
var financeHeld=await finance.ReadAsync(admin.Id,7,1,1,default);
if(financeHeld is not {ReservedRial:"500",SmsSettledRial:"300",SmsAttemptCount:2,CurrentTariffRial:"500"}||
    financeHeld.SmsRows.Count!=1||financeHeld.SmsStates.Single(x=>x.State=="unknown").Count!=1||
    await finance.ReadAsync(owner.Id,7,1,1,default)!=null)
    throw new Exception("Financial reports must distinguish held amounts from settled SMS and deny providers.");
var financeOtherPage=await finance.ReadAsync(admin.Id,7,2,1,default);
if(financeOtherPage?.SmsRows.Count!=1||financeOtherPage.SmsRows[0].Id==financeHeld.SmsRows[0].Id)
    throw new Exception("SMS report pagination failed.");
clock.Now=now.AddHours(13);
if((await smsOutbox.StatusCandidatesAsync(now.AddDays(-1),interval,default)).Contains(secondSms.Id))throw new Exception("Out-of-window lookup attempted.");
clock.Now=now.AddMinutes(5);
var retryProof=await smsOutbox.ClaimStatusAsync(secondSms.Id,now.AddDays(-1),interval,default)??throw new Exception("Status recheck missing.");
if(await smsOutbox.CompleteStatusAsync(statusClaim,new(statusClaim.LocalId,10,888),default)!=SmsReconciliationOutcome.Conflict||
    await smsOutbox.CompleteStatusAsync(retryProof,new(retryProof.LocalId,4,777),default)!=SmsReconciliationOutcome.Conflict||
    await smsOutbox.CompleteStatusAsync(retryProof,new(retryProof.LocalId,4,888),default)!=SmsReconciliationOutcome.Settled||
    await smsOutbox.CompleteStatusAsync(retryProof,new(retryProof.LocalId,4,888),default)!=SmsReconciliationOutcome.Settled)
    throw new Exception("Reconciled settlement or replay failed.");
var reconciled=await wallet.ReadAsync(owner.Id,watchBusiness.Id,false,1,50,default);
if(reconciled?.ReservedRial!="0"||reconciled.BalanceRial!="200"||reconciled.Deliveries.Single(d=>d.Id==secondSms.Id).LastStatusCode!=4||
   await db.SmsWalletEntries.CountAsync(x=>x.BusinessId==watchBusiness.Id&&x.SourceId==secondSms.Id)!=1)
    throw new Exception("Reconciliation did not settle immutable debit once.");
Console.WriteLine("SMS status lookup throttle, concurrent claim, mismatch/invalid and stale proof rejection, 12-hour window, verified settlement and no resend passed.");

// Provider-neutral payment verification: real PostgreSQL, fake verifier, no external charge.
var paymentCore=new PaymentSettlement(db,scope,bookingEngine,wallet,clock);
var payRequest=Guid.NewGuid();
var intent=await paymentCore.CreateWalletIntentAsync(owner.Id,watchBusiness.Id,payRequest,"test-verified-gateway",123,default);
if(intent.Id is null||intent.Outcome!=PaymentOutcome.Saved||
   (await paymentCore.CreateWalletIntentAsync(owner.Id,watchBusiness.Id,payRequest,"test-verified-gateway",123,default)).Id!=intent.Id||
   (await paymentCore.CreateWalletIntentAsync(owner.Id,watchBusiness.Id,payRequest,"test-verified-gateway",124,default)).Outcome!=PaymentOutcome.Conflict||
   (await paymentCore.CreateWalletIntentAsync(customer.Id,watchBusiness.Id,Guid.NewGuid(),"test-verified-gateway",123,default)).Outcome!=PaymentOutcome.NotFound)
    throw new Exception("Payment intent ownership/idempotency failed.");
if(await paymentCore.VerifyAndSettleAsync(intent.Id.Value,new SyntheticPaymentVerifier(null),default)!=PaymentOutcome.Unverified||
   await paymentCore.BindGatewayAuthorityAsync(customer.Id,intent.Id.Value,"fixture-authority-one",default)!=PaymentOutcome.NotFound||
   await paymentCore.BindGatewayAuthorityAsync(owner.Id,intent.Id.Value,"fixture-authority-one",default)!=PaymentOutcome.Saved||
   await paymentCore.BindGatewayAuthorityAsync(owner.Id,intent.Id.Value,"fixture-other-authority",default)!=PaymentOutcome.Conflict)
    throw new Exception("Unbound or foreign payment initiation accepted.");
var proof=new PaymentVerification("test-verified-gateway","fixture-authority-one","fixture-reference-one",123,"IRR");
foreach(var wrong in new[]{proof with {AmountRial=124},proof with {Currency="USD"},proof with {Authority="wrong"},proof with {Gateway="wrong"}})
    if(await paymentCore.VerifyAndSettleAsync(intent.Id.Value,new SyntheticPaymentVerifier(wrong),default)!=PaymentOutcome.Unverified)
        throw new Exception("Mismatched gateway receipt accepted.");
if(await db.VerifiedWalletPayments.AnyAsync(p=>p.Id==intent.Id))throw new Exception("Unverified payment credited.");
var paymentResults=await Task.WhenAll(Enumerable.Range(0,6).Select(async _=>{
    await using var separate=new OperationsDbContext(OperationsDbContext.Configure(new(),connection).Options);
    var scoped=new TenantScope(separate);var ledger=new SmsWallet(separate,scoped,clock);
    return await new PaymentSettlement(separate,scoped,new BookingEngine(separate,scoped,clock),ledger,clock)
        .VerifyAndSettleAsync(intent.Id.Value,new SyntheticPaymentVerifier(proof),default);
}));
if(paymentResults.Any(r=>r!=PaymentOutcome.Saved)||await db.VerifiedWalletPayments.CountAsync(p=>p.Id==intent.Id)!=1||
   await db.SmsWalletEntries.CountAsync(x=>x.BusinessId==watchBusiness.Id&&x.SourceId==intent.Id)!=1)
    throw new Exception("Verified wallet payment not settled exactly once.");
var paidPlan=await new Subscriptions(db,scope,clock).SavePlanAsync(admin.Id,null,new PlanInput("Synthetic paid plan",20,2000,true),default);
if(paidPlan.Id is null)throw new Exception("Paid plan fixture missing.");
var subIntent=await paymentCore.CreateSubscriptionIntentAsync(owner.Id,watchBusiness.Id,Guid.NewGuid(),"test-verified-gateway",paidPlan.Id.Value,default);
if(subIntent.Id is null||await paymentCore.BindGatewayAuthorityAsync(owner.Id,subIntent.Id.Value,"fixture-authority-two",default)!=PaymentOutcome.Saved)
    throw new Exception("Subscription intent missing.");
await new Subscriptions(db,scope,clock).SavePlanAsync(admin.Id,paidPlan.Id,new PlanInput("Edited paid plan",30,3000,true),default);
var subProof=new PaymentVerification("test-verified-gateway","fixture-authority-two","fixture-reference-two",2000,"IRR");
if(await paymentCore.VerifyAndSettleAsync(subIntent.Id.Value,new SyntheticPaymentVerifier(subProof with {Reference=proof.Reference}),default)!=PaymentOutcome.Conflict||
   await paymentCore.VerifyAndSettleAsync(subIntent.Id.Value,new SyntheticPaymentVerifier(subProof),default)!=PaymentOutcome.Saved||
   await paymentCore.VerifyAndSettleAsync(subIntent.Id.Value,new SyntheticPaymentVerifier(subProof),default)!=PaymentOutcome.Saved)
    throw new Exception("Subscription receipt verification failed.");
var paidGrant=await db.BusinessSubscriptions.AsNoTracking().SingleAsync(s=>s.VerifiedPaymentIntentId==subIntent.Id);
if(paidGrant.DurationDays!=20||paidGrant.PriceRial!=2000||paidGrant.PlanName!="Synthetic paid plan"||
   await db.VerifiedWalletPayments.AnyAsync(p=>p.Id==subIntent.Id))throw new Exception("Purchased subscription snapshot incorrect or wallet credited.");
var paymentHistory=await paymentCore.HistoryAsync(owner.Id,watchBusiness.Id,false,1,50,default);
if(paymentHistory?.Count!=2||paymentHistory.Any(p=>p.State!="settled")||await paymentCore.HistoryAsync(customer.Id,watchBusiness.Id,false,1,50,default)!=null)
    throw new Exception("Payment history tenant scope failed.");
Console.WriteLine("Verified-only payment intent ownership, currency/amount/authority checks, concurrent atomic wallet credit and purchased subscription snapshot passed; no real charge.");
// Distinct gateway and exact-integer reporting above JavaScript's safe integer range.
var sandboxFixture=new VerifiedWalletPayment {Id=Guid.NewGuid(),BusinessId=b2.Id,Gateway=SandboxPayments.Gateway,
    Reference="synthetic-report-fixture",AmountRial=9007199254740993,VerifiedUtc=clock.Now};
db.Add(sandboxFixture);await db.SaveChangesAsync();
if((await wallet.CreditVerifiedPaymentAsync(sandboxFixture.Id,default)).Outcome!=WalletOutcome.Saved)throw new Exception("Sandbox reporting fixture missing.");
var finalFinance=await finance.ReadAsync(admin.Id,30,1,25,default);
if(finalFinance is not {ReservedRial:"0",SmsSettledRial:"800",SmsAttemptCount:2}||
    finalFinance.SmsStates.Single().State!="accepted"||
    finalFinance.VerifiedFunding.Single(x=>x.Gateway=="test-verified-gateway"&&x.Purpose=="wallet").AmountRial!="123"||
    finalFinance.VerifiedFunding.Single(x=>x.Gateway=="test-verified-gateway"&&x.Purpose=="subscription").AmountRial!="2000"||
    finalFinance.VerifiedFunding.Single(x=>x.Gateway==SandboxPayments.Gateway).AmountRial!="9007199254740993")
    throw new Exception("Financial report misstated verified funding, sandbox separation, or exact SMS debit.");
clock.Now=now.AddDays(8);
var laterFinance=await finance.ReadAsync(admin.Id,7,1,25,default);
if(laterFinance is not {SmsSettledRial:"0",SmsAttemptCount:0,VerifiedFunding.Count:0}||
    laterFinance.WalletBalanceRial!=finalFinance.WalletBalanceRial)
    throw new Exception("Financial range must not hide current wallet balances or include older movements.");
clock.Now=now.AddMinutes(5);
Console.WriteLine("Admin financial reports: exact verified funding and SMS settlements, sandbox separation, holds, role isolation, bounded pages and range filtering passed.");
// Exact recurrence unit persistence and snapshot invariants (separate service from booking duration).
clock.Now=now;
var temporalBusiness=profile.Id!.Value;
var temporalCategory=category.Id!.Value;
var hourlyService=await providerBusinesses.AddServiceAsync(newProvider,temporalBusiness,temporalCategory,"Synthetic hourly service",2,default,recurrenceUnit:"hour");
if(hourlyService.Id is not Guid hourlyId||
   (await providerBusinesses.AddServiceAsync(newProvider,temporalBusiness,temporalCategory,"Invalid calendar recurrence",121,default,recurrenceUnit:"month")).Outcome!=BusinessOutcome.Invalid)
    throw new Exception("Hourly valid / calendar invalid service rule failed.");
var temporalDate=ServiceRecurrence.Today(now).AddDays(-1);
var hourlyInput=new ProductionVisitInput(null,Guid.NewGuid(),link.RelationshipId!.Value,hourlyId,temporalDate,null,null,[],new TimeOnly(10,15));
var hourlyVisit=await providerVisits.SaveAsync(newProvider,temporalBusiness,hourlyInput,default);
if(hourlyVisit.Id is not Guid hourlyVisitId|| (await providerVisits.SaveAsync(newProvider,temporalBusiness,hourlyInput,default)).Id!=hourlyVisitId)
    throw new Exception("Hourly visit or idempotent replay failed.");
if((await providerVisits.SaveAsync(newProvider,temporalBusiness,hourlyInput with {RequestId=Guid.NewGuid(),VisitTime=null},default)).Outcome!=VisitOutcome.Invalid)
    throw new Exception("Hourly visit without clock was accepted.");
var exactHour=(await providerVisits.ProviderHistoryAsync(newProvider,temporalBusiness,0,100,default))!.Single(v=>v.Id==hourlyVisitId);
if(exactHour.RecurrenceUnit!="hour"||exactHour.RecurrenceCount!=2||exactHour.BaseDue!=temporalDate||exactHour.BaseDueAtUtc-exactHour.VisitedAtUtc!=TimeSpan.FromHours(2))
    throw new Exception("Exact hourly snapshot was not persisted.");
if((await providerBusinesses.EditServiceAsync(newProvider,temporalBusiness,hourlyId,"Synthetic hourly service",1,default,recurrenceUnit:"month")).Outcome!=BusinessOutcome.Saved||
    (await providerVisits.SaveAsync(newProvider,temporalBusiness,hourlyInput with {Id=hourlyVisitId,RequestId=null,Note="Updated historic hour"},default)).Outcome!=VisitOutcome.Saved)
    throw new Exception("Service cadence change or historic edit failed.");
var historicHour=(await providerVisits.CustomerHistoryAsync(customer.Id,temporalBusiness,0,100,default))!.Single(v=>v.Id==hourlyVisitId);
if(historicHour.RecurrenceUnit!="hour"||historicHour.RecurrenceCount!=2||historicHour.BaseDueAtUtc!=exactHour.BaseDueAtUtc)
    throw new Exception("Historic hour changed after service edit.");
var monthVisit=await providerVisits.SaveAsync(newProvider,temporalBusiness,hourlyInput with {RequestId=Guid.NewGuid(),VisitTime=null,Date=new DateOnly(2025,9,22)},default);
if(monthVisit.Id is not Guid monthVisitId)throw new Exception("Persian monthly visit not saved.");
var exactMonth=(await providerVisits.ProviderHistoryAsync(newProvider,temporalBusiness,0,100,default))!.Single(v=>v.Id==monthVisitId);
var expectedMonth=ServiceRecurrence.Create(1,"month")!.Calculate(new DateOnly(2025,9,22),null,null,now)!.BaseDue;
if(exactMonth.RecurrenceUnit!="month"||exactMonth.BaseDue!=expectedMonth||exactMonth.BaseDueAtUtc!=null)
    throw new Exception("Exact Persian monthly snapshot not stored.");
// Latest hour keeps precise eligibility and stable per-instant source; the historical day contract remains intact.
var currentHour=(await new RecurringDueQueries(db,scope).ForCustomer(customer.Id,temporalBusiness,0,100,default)).Single(v=>v.VisitId==hourlyVisitId);
if(currentHour.EffectiveDueAtUtc is null||RecurringReminderTiming.IsDue(currentHour,currentHour.EffectiveDueAtUtc.Value.AddMinutes(1))||
   !RecurringReminderTiming.TryReadVisit(RecurringReminderTiming.SourceKey(currentHour),out var sourceVisit)||sourceVisit!=hourlyVisitId)
    throw new Exception("Clock-aware recurring notification eligibility/source failed.");
Console.WriteLine("PostgreSQL hourly/monthly recurrence, same-day due, validation, immutable history and exact reminder source passed.");
await AppointmentReminderChecks.RunAsync(connection);

sealed class AdjustableClock(DateTimeOffset now):TimeProvider
{
    public DateTimeOffset Now {get;set;}=now;
    public override DateTimeOffset GetUtcNow()=>Now;
}

sealed class SyntheticPaymentVerifier(PaymentVerification? proof):IPaymentVerifier
{
    public Task<PaymentVerification?> VerifyAsync(string authority,CancellationToken ct)=>Task.FromResult(proof);
}
