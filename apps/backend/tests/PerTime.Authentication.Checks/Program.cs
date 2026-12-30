using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using SkiaSharp;
using PerTime.Api;
using PerTime.Identity;
using PerTime.Identity.Postgres;
using PerTime.Operations;
using PerTime.Operations.Postgres;

await ApplicationBoundaryChecks.RunAsync();
if(args is ["--application-architecture"])return;

// Published Kavenegar wire protocol, tested with a fake HTTP handler and a synthetic key.
// No actual network request, provider credentials or real SMS.
var fakeTransport = new KavenegarFakeHandler();
using(var fakeClient=new HttpClient(fakeTransport))
using(var adapter=new KavenegarSms(fakeClient,"SyntheticKeyOnlyForTests","synthetic-template","100000"))
{
    IranianMobileNumber.TryParse("09000000001",out var recipient);
    await adapter.SendAsync(recipient!,"0123",default);
    Check(fakeTransport.Calls==1&&fakeTransport.ValidOtp,"Kavenegar OTP form protocol including leading zero");
    foreach(var malformed in new[]{"123", "123456", "۱۲۳۴", "12a4"})
    {
        try{await adapter.SendAsync(recipient!,malformed,default);throw new Exception("Invalid OTP accepted.");}
        catch(SmsTransportException){Check(fakeTransport.Calls==1,"Invalid OTP rejected before sending");}
    }
    Check(await adapter.SendReminderAsync(recipient!,"Synthetic reminder",42,default)==123,"Kavenegar reminder acknowledgement");
    Check(fakeTransport.ValidReminder,"Kavenegar reminder form protocol");
    var status=await adapter.LookupAsync(42,default);
    Check(fakeTransport.ValidLookup&&status.LocalId==42&&status.StatusCode==10&&status.ProviderMessageId==123,"Exact local-ID status protocol");
    fakeTransport.StatusBody="{\"return\":{\"status\":200},\"entries\":[{\"localid\":\"43\",\"messageid\":123,\"status\":10}]}";
    try{await adapter.LookupAsync(42,default);throw new Exception("Mismatched local id accepted.");}
    catch(SmsTransportException){ }
    fakeTransport.StatusBody="{\"return\":{\"status\":200},\"entries\":[{\"localid\":\"42\",\"messageid\":0,\"status\":100}]}";
    status=await adapter.LookupAsync(42,default);
    Check(status.StatusCode==100&&status.ProviderMessageId is null,"Unconfirmed lookup does not provide receipt");
    fakeTransport.StatusBody=null;
    fakeTransport.Reject=true;
    try{await adapter.SendAsync(recipient!,"0123",default);throw new Exception("Provider rejection accepted.");}
    catch(SmsTransportException error){Check(!error.Message.Contains("SyntheticKeyOnlyForTests"),"Safe provider rejection");}
    fakeTransport.Reject=false;fakeTransport.Unknown=true;
    var before=fakeTransport.Calls;
    try{await adapter.SendAsync(recipient!,"0123",default);throw new Exception("Unknown transport accepted.");}
    catch(SmsTransportException error){Check(fakeTransport.Calls==before+1&&!error.Message.Contains("SyntheticKeyOnlyForTests"),"No blind transport retry");}
}
var plainTransport = new KavenegarFakeHandler();
using(var plainClient=new HttpClient(plainTransport))
using(var plainAdapter=new KavenegarSms(plainClient,"SyntheticKeyOnlyForTests","",null,"send"))
{
    IranianMobileNumber.TryParse("09000000001",out var recipient);
    await plainAdapter.SendAsync(recipient!,"0123",default);
    Check(plainTransport.Calls==1&&plainTransport.ValidPlainOtp,"Standard OTP SMS protocol omits optional sender and retains leading zero");
    plainTransport.Unknown=true;
    try{await plainAdapter.SendAsync(recipient!,"0123",default);throw new Exception("Unknown SMS outcome accepted.");}
    catch(SmsTransportException){Check(plainTransport.Calls==2,"No resend or verify fallback after unknown SMS outcome");}
}
#if LOCAL_ACCEPTANCE_TEST
// A failed, timed-out, or cancelled local delivery invalidates only its matching
// challenge; the original shared-mobile cooldown remains in force.
var localOtp=new WorkspaceIdentity.Challenges(true);
var failedIssue=localOtp.Issue("+989000009090","customer")!.Value;
localOtp.Invalidate("+989000009090","customer",Guid.NewGuid());
Check(localOtp.Issue("+989000009090","provider") is null,"Live SQLite cooldown cannot be bypassed via another role");
localOtp.Invalidate("+989000009090","customer",failedIssue.Id);
Check(!localOtp.Consume("+989000009090","customer",failedIssue.Id,failedIssue.Code),"Failed delivery invalidates exact local challenge");
Check(localOtp.Issue("+989000009090","customer") is null,"Failed local delivery retains cooldown");
var localFixture=new WorkspaceIdentity.Challenges(false);
var fixtureIssue=localFixture.Issue("+989000009091","customer")!.Value;
localFixture.Invalidate("+989000009091","customer",Guid.NewGuid());
Check(localFixture.Consume("+989000009091","customer",fixtureIssue.Id,fixtureIssue.Code),"Wrong challenge invalidation cannot cancel another fixture");
#endif
Console.WriteLine("Kavenegar request/acknowledgement and local-ID status fake transport checks passed; no real messages or live lookup.");
if(args is ["--otp-only"])return;
#if LOCAL_ACCEPTANCE_TEST
await PanelProxyChecks.RunAsync();
#endif
using(var workerMetrics=new ReminderWorkerMetrics())
using(var listener=new System.Diagnostics.Metrics.MeterListener())
{
    var generatedCount=0L;var failedCount=0L;var durationCount=0;
    listener.InstrumentPublished=(instrument,source)=>{if(instrument.Meter.Name=="PerTime.Operations")source.EnableMeasurementEvents(instrument);};
    listener.SetMeasurementEventCallback<long>((instrument,value,tags,state)=>{
        Check(tags.Length==0,"Worker metric contains no identifying tags");
        if(instrument.Name=="pertime.reminders.generated")generatedCount+=value;
        if(instrument.Name=="pertime.reminders.passes.failed")failedCount+=value;
    });
    listener.SetMeasurementEventCallback<double>((instrument,value,tags,state)=>{if(instrument.Name=="pertime.reminders.pass.duration")durationCount++;});
    listener.Start();workerMetrics.RecordSuccess(3,10);workerMetrics.RecordFailure(20);listener.RecordObservableInstruments();
    Check(generatedCount==3&&failedCount==1&&durationCount==2,"Worker aggregate measurements recorded");
}

// Startup must fail before provider calls when outbound OTP is enabled without its required secret.
var invalidConfiguration=new Microsoft.Extensions.Configuration.ConfigurationBuilder()
    .AddInMemoryCollection(new Dictionary<string,string?>{{"Kavenegar:OtpEnabled","true"}}).Build();
try
{
    new Microsoft.Extensions.DependencyInjection.ServiceCollection().AddPerTimeRuntime(invalidConfiguration);
    throw new Exception("Invalid enabled OTP configuration accepted.");
}
catch(InvalidOperationException error){Check(error.Message=="Enabled OTP delivery requires the Identity OTP key.","Missing OTP security key fails closed");}

var missingStatusConfig=new Microsoft.Extensions.Configuration.ConfigurationBuilder()
    .AddInMemoryCollection(new Dictionary<string,string?>{{"ConnectionStrings:PerTime","Host=127.0.0.1;Database=pertime_test_config"},{"Kavenegar:ReconciliationEnabled","true"}}).Build();
try
{
    new Microsoft.Extensions.DependencyInjection.ServiceCollection().AddPerTimeRuntime(missingStatusConfig);
    throw new Exception("Unconfigured status reconciliation accepted.");
}
catch(InvalidOperationException error){Check(error.Message=="Enabled SMS reconciliation requires approved secret, cutover and polling interval.","Unconfigured reconciliation fails closed");}

var connection = Environment.GetEnvironmentVariable("PERTIME_AUTH_TEST_CONNECTION")
    ?? throw new InvalidOperationException("Set a disposable local PostgreSQL connection.");
var parsed = new NpgsqlConnectionStringBuilder(connection);
if (parsed.Host != "127.0.0.1" || parsed.Database is null || !parsed.Database.StartsWith("pertime_test_", StringComparison.Ordinal))
    throw new InvalidOperationException("Only a disposable loopback test database is permitted.");
var identityOptions = new DbContextOptionsBuilder<IdentityDbContext>().UseNpgsql(connection).Options;
await using (var identity = new IdentityDbContext(identityOptions)) await identity.Database.MigrateAsync();
var allowedBusiness = Guid.NewGuid();
var allowedService = Guid.NewGuid();
var bookingDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(3);
var pendingBusiness = Guid.NewGuid();
var otherBusiness = Guid.NewGuid();
var ownNotification = Guid.NewGuid();
var foreignNotification = Guid.NewGuid();
await using (var operations = new OperationsDbContext(OperationsDbContext.Configure(new(), connection).Options))
{
    await operations.Database.MigrateAsync();
    var account = new Account { Id = Guid.NewGuid(), Mobile = "+989000000001", DisplayName = "Synthetic account", CreatedUtc = DateTimeOffset.UtcNow };
    var provider = new Account { Id = Guid.NewGuid(), Mobile = "+989000000002", DisplayName = "Synthetic provider", CreatedUtc = DateTimeOffset.UtcNow };
    var owner = new Account { Id = Guid.NewGuid(), Mobile = "+989000000005", DisplayName = "Synthetic owner", CreatedUtc = DateTimeOffset.UtcNow };
    var administrator=new Account{Id=Guid.NewGuid(),Mobile="+989000000006",DisplayName="Synthetic admin",CreatedUtc=DateTimeOffset.UtcNow};
    operations.Accounts.AddRange(account, provider, owner, administrator);
    operations.AccountRoles.Add(new AccountRole{AccountId=administrator.Id,Role="admin"});
    operations.AccountRoles.Add(new AccountRole { AccountId = owner.Id, Role = "provider" });
    var rootCategory=new ServiceCategory{Id=Guid.NewGuid(),Name="Synthetic main category"};
    var category = new ServiceCategory { Id = Guid.NewGuid(), Name = "Synthetic category",ParentId=rootCategory.Id };
    var grantedRelation = new CustomerRelationship { Id = Guid.NewGuid(), BusinessId = allowedBusiness, CustomerAccountId = account.Id, Mobile = account.Mobile, DisplayName = "Synthetic account", ConsentState = "granted", ConsentedUtc = DateTimeOffset.UtcNow, CreatedUtc = DateTimeOffset.UtcNow };
    var service = new BusinessService { Id = allowedService, BusinessId = allowedBusiness, CategoryId = category.Id, Name = "Synthetic service", IntervalDays = 30 };
    var date = DateOnly.FromDateTime(DateTime.UtcNow);
    operations.AddRange(rootCategory,category,
        new Business { Id = allowedBusiness, OwnerAccountId = owner.Id, Name = "Allowed business", CategoryId=category.Id, Latitude=35.6892, Longitude=51.3890, CreatedUtc = DateTimeOffset.UtcNow },
        new Business { Id = pendingBusiness, OwnerAccountId = provider.Id, Name = "Pending business", CategoryId=category.Id, City="كراج", Address="Private business address", ContactFirstName="Private owner name", Latitude=35.8400, Longitude=50.9400, CreatedUtc = DateTimeOffset.UtcNow },
        new Business { Id = otherBusiness, OwnerAccountId = provider.Id, Name = "Other business", CreatedUtc = DateTimeOffset.UtcNow },
        new BusinessPhoto{BusinessId=pendingBusiness,Jpeg=Raster(12,12,SKEncodedImageFormat.Jpeg),UpdatedUtc=DateTimeOffset.UtcNow},
        new BusinessPhoto{BusinessId=otherBusiness,Jpeg=Raster(12,12,SKEncodedImageFormat.Jpeg),UpdatedUtc=DateTimeOffset.UtcNow},
        grantedRelation,
        new CustomerRelationship { Id = Guid.NewGuid(), BusinessId = pendingBusiness, CustomerAccountId = account.Id, Mobile = account.Mobile, DisplayName = "Pending", ConsentState = "pending", CreatedUtc = DateTimeOffset.UtcNow },
        new CustomerRelationship { Id = Guid.NewGuid(), BusinessId = otherBusiness, CustomerAccountId = account.Id, Mobile = account.Mobile, DisplayName = "Revoked", ConsentState = "revoked", CreatedUtc = DateTimeOffset.UtcNow },
        service,
        new WorkInterval {Id=Guid.NewGuid(),BusinessId=allowedBusiness,Weekday=((int)bookingDate.DayOfWeek+1)%7,Ordinal=1,Start=new(9,0),End=new(12,0)},
        new ServiceVisit { Id = Guid.NewGuid(), BusinessId = allowedBusiness, CustomerRelationshipId = grantedRelation.Id, BusinessServiceId = service.Id, ServiceName = service.Name, VisitedOn = date, BaseDue = date.AddDays(30), ProviderDue = date.AddDays(30), Note = "Private provider note", CreatedUtc = DateTimeOffset.UtcNow });
    operations.AccountRoles.Add(new AccountRole { AccountId = provider.Id, Role = "provider" });
    operations.Notifications.AddRange(
        new Notification{Id=ownNotification,RecipientAccountId=account.Id,BusinessId=allowedBusiness,SourceKey="fixture:1",Kind="recurring_due",Message="Synthetic reminder",CreatedUtc=DateTimeOffset.UtcNow},
        new Notification{Id=foreignNotification,RecipientAccountId=provider.Id,BusinessId=otherBusiness,SourceKey="fixture:2",Kind="recurring_due",Message="Other reminder",CreatedUtc=DateTimeOffset.UtcNow});
    operations.AccountRoles.Add(new AccountRole { AccountId = account.Id, Role = "customer" });
    await operations.SaveChangesAsync();
}
using var rsa = RSA.Create(2048);
var request = new CertificateRequest("CN=localhost", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddHours(1));
var builder = WebApplication.CreateBuilder();
builder.Logging.ClearProviders(); // Synthetic delivery data must never be logged.
builder.Configuration["ConnectionStrings:PerTime"] = connection;
builder.Configuration["Identity:OtpKey"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
builder.WebHost.ConfigureKestrel(k => k.Listen(IPAddress.Loopback, 0, listen => listen.UseHttps(certificate)));
builder.Services.AddDbContext<OperationsDbContext>(o => o.UseNpgsql(connection));
builder.Services.AddPerTimeRuntime(builder.Configuration);
builder.Services.AddSingleton<PerTime.Api.BookingRealtimeBus>();
var delivery = new TestDelivery();
builder.Services.AddSingleton<IOtpDelivery>(delivery);
await using var app = builder.Build();
app.UseAuthentication(); app.UseAuthorization(); app.UseRateLimiter(); app.MapIdentityEndpoints(); app.MapOperationsReadEndpoints(); app.MapRecurringWriteEndpoints(); app.MapNotificationEndpoints(); app.MapBookingEndpoints(); app.MapCheckInEndpoints(); app.MapSubscriptionEndpoints(); app.MapWalletEndpoints(); app.MapPaymentReadEndpoints(); app.MapConsentEndpoints(); app.MapSupportEndpoints(); app.MapAdminReportEndpoints(); app.MapCatalogEndpoints(); app.MapProviderBusinessEndpoints(); app.MapBusinessPhotoEndpoints(); app.MapVisitEndpoints(); app.MapCapacityEndpoints();
await app.StartAsync();
try
{
    var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
    var cookies = new CookieContainer();
    using var handler = new HttpClientHandler
    {
        CookieContainer = cookies,
        ServerCertificateCustomValidationCallback = (_, cert, _, _) => cert?.Thumbprint == certificate.Thumbprint
    };
    using var client = new HttpClient(handler) { BaseAddress = new Uri(address) };
    const string mobile = "09000000001";
    const string wrongRoleMobile = "09000000002";
    const string unknownMobile = "09000000003";
    const string root = "/api/v1/identity";
    Check((await client.GetAsync(root + "/me")).StatusCode == HttpStatusCode.Unauthorized, "Anonymous access denied");
    Check((await client.PostAsJsonAsync(root + "/otp/request", new { mobile })).StatusCode == HttpStatusCode.Forbidden, "Missing write header rejected");
    client.DefaultRequestHeaders.Add("X-PerTime-Identity", "1");
    var issued = await client.PostAsJsonAsync(root + "/otp/request", new { mobile });
    Check(issued.IsSuccessStatusCode, "Issued OTP");
    var challenge = await issued.Content.ReadFromJsonAsync<Challenge>() ?? throw new Exception("No challenge");
    Check(challenge.TestCode is null && issued.Headers.CacheControl?.NoStore == true, "Live OTP does not expose a test code");
    var liveMode=await client.GetFromJsonAsync<AccessMode>(root+"/access-mode");
    Check(liveMode is {TestAuthentication:false,AdminPasswordEnabled:false,IndependentSessions:true},"Live access mode reports secure authentication");
    Check((await client.PostAsJsonAsync(root+"/admin/login",new {username="synthetic",password="invalid"})).StatusCode==HttpStatusCode.NotFound,
        "Live password shortcut route absent");
    Check((await client.PostAsJsonAsync(root + "/otp/request", new { mobile })).StatusCode == HttpStatusCode.TooManyRequests, "Resend blocked");
    var validCode = delivery.Take();
    var wrongCode = validCode == "0000" ? "0001" : "0000";
    Check((await client.PostAsJsonAsync(root + "/otp/verify", new { mobile, challenge.ChallengeId, code = wrongCode, role = "customer" })).StatusCode == HttpStatusCode.Unauthorized, "Incorrect code denied");
    var verified = await client.PostAsJsonAsync(root + "/otp/verify", new { mobile, challenge.ChallengeId, code = validCode, role = "customer" });
    Check(verified.IsSuccessStatusCode, "Valid code signs in");
    var cookie = verified.Headers.GetValues("Set-Cookie").Single();
    Check(cookie.Contains("__Host-pertime-session-customer=") && cookie.Contains("httponly", StringComparison.OrdinalIgnoreCase)
        && cookie.Contains("secure", StringComparison.OrdinalIgnoreCase) && cookie.Contains("samesite=strict", StringComparison.OrdinalIgnoreCase)
        && !cookie.Contains("domain=", StringComparison.OrdinalIgnoreCase), "Secure host-only cookie");
    Check((await client.GetAsync(root + "/me")).IsSuccessStatusCode, "Authenticated session");
    var ownProfile=await client.GetStringAsync(root+"/me");
    Check(ownProfile.Contains("Synthetic account")&&ownProfile.Contains("maskedMobile")&&!ownProfile.Contains("+989000000001"),"Authenticated own profile with masked mobile only");

    const string operationsRoot = "/api/v1/operations";
    var customerBusinesses = await client.GetFromJsonAsync<BusinessResult[]>(operationsRoot + "/customer/businesses");
    Check(customerBusinesses?.Length == 1 && customerBusinesses[0].Id == allowedBusiness && customerBusinesses[0].CategoryName=="Synthetic category"&&customerBusinesses[0].MainCategoryName=="Synthetic main category", "Only granted customer businesses visible with actual category and main category");
    Check(customerBusinesses?.Single() is {Latitude:35.6892,Longitude:51.3890},"Consented customer sees exact saved business coordinates");
    var explore=operationsRoot+"/customer/explore";
    var firstExplore=await client.GetFromJsonAsync<ExploreResult>(explore+"?size=1");
    Check(firstExplore is {HasMore:true}&&firstExplore.Items.Single() is {IsMember:true} member&&member.Id==allowedBusiness,
        "Discovery places active membership first");
    var secondExplore=await client.GetFromJsonAsync<ExploreResult>(explore+$"?size=1&afterId={allowedBusiness}&afterMember=true");
    Check(secondExplore is {HasMore:false}&&secondExplore.Items.Single() is {IsMember:false,HasPhoto:false,IsSaved:false,IsMuted:false} publicBusiness&&publicBusiness.Id==pendingBusiness,
        "Discovery loads next registered nonmember page and excludes incomplete business; private flags are withheld");
    var publicJson=await client.GetStringAsync(explore+"?query="+Uri.EscapeDataString("کراج"));
    Check(publicJson.Contains(pendingBusiness.ToString())&&!publicJson.Contains(allowedBusiness.ToString())&&
          !publicJson.Contains("Private business address")&&!publicJson.Contains("Private owner name")&&!publicJson.Contains("ownerAccountId")&&!publicJson.Contains("mobile")&&!publicJson.Contains("latitude")&&!publicJson.Contains("longitude"),
        "Normalized Persian discovery search and minimal public projection");
    var profileJson=await client.GetStringAsync(explore+"/"+pendingBusiness);
    Check(profileJson.Contains(pendingBusiness.ToString())&&!profileJson.Contains("Private business address")&&!profileJson.Contains("Private owner name")&&
          !profileJson.Contains("ownerAccountId")&&!profileJson.Contains("mobile")&&!profileJson.Contains("latitude")&&!profileJson.Contains("longitude"),
        "Direct public profile preserves discovery privacy");
    Check((await client.GetFromJsonAsync<ExploreResult>(explore+"?category="+firstExplore!.Categories.Single().Id))?.Items.Length==2,
        "Root category filter covers both member and public rows");
    Check((await client.GetAsync(explore+"?size=51")).StatusCode==HttpStatusCode.BadRequest&&
          (await client.GetAsync(explore+$"?afterId={allowedBusiness}")).StatusCode==HttpStatusCode.BadRequest,
        "Discovery size and cursor validation");
    Check((await client.GetAsync(operationsRoot+$"/customer/businesses/{pendingBusiness}/booking-options")).StatusCode==HttpStatusCode.NotFound,
        "Public discovery never grants booking access");
    var customerPhotoPath=operationsRoot+$"/customer/businesses/{allowedBusiness}/photo";
    var ownerPhotoPath=operationsRoot+$"/provider/businesses/{allowedBusiness}/photo";
    Check((await client.GetAsync(customerPhotoPath)).StatusCode==HttpStatusCode.NotFound,"Absent photo returns not found");
    Check((await client.GetAsync(operationsRoot+$"/customer/businesses/{pendingBusiness}/photo")).StatusCode==HttpStatusCode.NotFound&&
        (await client.GetAsync(operationsRoot+$"/customer/businesses/{otherBusiness}/photo")).StatusCode==HttpStatusCode.NotFound,"Existing pending/revoked photos denied");
    Check((await client.PostAsync(ownerPhotoPath,ImageContent(Raster(12,12,SKEncodedImageFormat.Jpeg),"image/jpeg"))).StatusCode==HttpStatusCode.Forbidden,"Customer photo upload denied");
    Check((await client.DeleteAsync(ownerPhotoPath)).StatusCode==HttpStatusCode.Forbidden,"Customer photo removal denied");
    var mutePath=operationsRoot+$"/customer/businesses/{allowedBusiness}/reminder-enabled";
    client.DefaultRequestHeaders.Remove("X-PerTime-Identity");
    Check((await client.PostAsJsonAsync(mutePath,new{enabled=false})).StatusCode==HttpStatusCode.Forbidden,"Mute requires write header");
    client.DefaultRequestHeaders.Add("X-PerTime-Identity","1");
    Check((await client.PostAsJsonAsync(operationsRoot+$"/customer/businesses/{pendingBusiness}/reminder-enabled",new{enabled=false})).StatusCode==HttpStatusCode.NotFound,"Pending mute denied");
    Check((await client.PostAsJsonAsync(mutePath,new{enabled=false})).StatusCode==HttpStatusCode.NoContent,"Mute without a configured lead interval");
    Check((await client.GetFromJsonAsync<BusinessResult[]>(operationsRoot+"/customer/businesses"))?.Single().IsMuted==true,"Scoped mute persisted in business list");
    var mutedPref=await client.GetFromJsonAsync<DuePreferences>(operationsRoot+$"/customer/businesses/{allowedBusiness}/preferences");
    Check(mutedPref is {Enabled:false,LeadDays:null,SmsEnabled:false},"No default lead invented; SMS opt-in off");
    var mutedOptions=await client.GetFromJsonAsync<BookingOptions>(operationsRoot+$"/customer/businesses/{allowedBusiness}/booking-options");
    Check(mutedOptions is {IsMuted:true,WorkIntervals.Count:1},"Real authorized working hours and mute state");
    Check((await client.PostAsJsonAsync(operationsRoot+$"/customer/businesses/{allowedBusiness}/capacity-watches",new{serviceId=allowedService,date=bookingDate,start=new TimeOnly(9,0),end=new TimeOnly(10,0)})).StatusCode==HttpStatusCode.Conflict,"Muted business cannot create capacity alert");
    Check((await client.PostAsJsonAsync(mutePath,new{enabled=true})).StatusCode==HttpStatusCode.NoContent&&
        (await client.GetFromJsonAsync<BusinessResult[]>(operationsRoot+"/customer/businesses"))?.Single().IsMuted==false,"Unmute restores internal reminders without SMS");
    var savedPath=operationsRoot+$"/customer/businesses/{allowedBusiness}/saved";
    Check(customerBusinesses?[0].IsSaved==false,"New business bookmark not implicitly saved");
    Check((await client.PostAsJsonAsync(savedPath,new{saved=true})).StatusCode==HttpStatusCode.NoContent&&
        (await client.PostAsJsonAsync(savedPath,new{saved=true})).StatusCode==HttpStatusCode.NoContent,"Customer bookmark idempotently saved");
    Check((await client.GetFromJsonAsync<BusinessResult[]>(operationsRoot+"/customer/businesses"))?.Single().IsSaved==true,"Scoped saved preference persisted");
    Check((await client.PostAsJsonAsync(operationsRoot+$"/customer/businesses/{pendingBusiness}/saved",new{saved=true})).StatusCode==HttpStatusCode.NotFound,"Pending business bookmark denied");
    Check((await client.GetFromJsonAsync<ExploreResult>(explore+"?savedOnly=true"))?.Items.Single().Id==allowedBusiness,"Discovery saved-only remains membership scoped");
    Check((await client.PostAsJsonAsync(savedPath,new{saved=false})).StatusCode==HttpStatusCode.NoContent&&
        (await client.GetFromJsonAsync<BusinessResult[]>(operationsRoot+"/customer/businesses"))?.Single().IsSaved==false,"Unsave persisted");

    var permittedVisits = await client.GetStringAsync(operationsRoot + $"/customer/businesses/{allowedBusiness}/visits");
    Check(permittedVisits.Contains("Synthetic service") && !permittedVisits.Contains("Private provider note") && !permittedVisits.Contains("customerRelationshipId"), "Customer visits exclude private provider data");
    var recurring = await client.GetStringAsync(operationsRoot + $"/customer/businesses/{allowedBusiness}/recurring");
    var aggregate = await client.GetStringAsync(operationsRoot + "/customer/recurring");
    Check(aggregate.Contains(allowedBusiness.ToString()) && !aggregate.Contains(pendingBusiness.ToString()) && !aggregate.Contains(otherBusiness.ToString()), "Aggregate recurrence only includes permitted businesses");
    Check(recurring.Contains("effectiveDue") && !recurring.Contains("relationshipId"), "Customer recurrence view contains effective due and no relationship identifier");
    Check((await client.GetAsync(operationsRoot + $"/customer/businesses/{pendingBusiness}/recurring")).StatusCode == HttpStatusCode.NotFound, "Pending recurring scope denied");
    Check((await client.GetAsync(operationsRoot + $"/customer/businesses/{pendingBusiness}/visits")).StatusCode == HttpStatusCode.NotFound, "Pending business inaccessible");
    Check((await client.GetAsync(operationsRoot + $"/customer/businesses/{otherBusiness}/visits")).StatusCode == HttpStatusCode.NotFound, "Revoked business inaccessible");
    Check((await client.GetAsync(operationsRoot + "/provider/businesses")).StatusCode == HttpStatusCode.Forbidden, "Customer cannot use provider endpoints");
    Check((await client.GetAsync(operationsRoot + "/customer/businesses?size=101")).StatusCode == HttpStatusCode.BadRequest, "Pagination bounded");
    var notesPath=operationsRoot+"/customer/notifications";
    Check((await client.GetAsync(notesPath+"?page=0")).StatusCode==HttpStatusCode.BadRequest&&
        (await client.GetAsync(notesPath+"?size=101")).StatusCode==HttpStatusCode.BadRequest,"Inbox pagination invalid bounds rejected by application");
    var notices=await client.GetStringAsync(notesPath);
    Check(notices.Contains(ownNotification.ToString())&&!notices.Contains(foreignNotification.ToString()),"Only recipient notifications visible");
    Check((await client.PostAsJsonAsync(notesPath+$"/{foreignNotification}/read",new{})).StatusCode==HttpStatusCode.NotFound,"Other recipient notification not writable");
    Check((await client.PostAsJsonAsync(notesPath+$"/{ownNotification}/read",new{})).StatusCode==HttpStatusCode.NoContent,"Mark notification read");
    var noticeRows=await client.GetFromJsonAsync<NoticeResult[]>(notesPath);
    Check(noticeRows?.Single(n=>n.Id==ownNotification).ReadUtc is not null,"Read state persisted for the requested reminder");
    var firstRead=noticeRows!.Single(n=>n.Id==ownNotification).ReadUtc;
    Check((await client.PostAsJsonAsync(notesPath+$"/{ownNotification}/read",new{})).StatusCode==HttpStatusCode.NoContent&&
        (await client.GetFromJsonAsync<NoticeResult[]>(notesPath))!.Single(n=>n.Id==ownNotification).ReadUtc==firstRead,"Idempotent mark-read preserves first timestamp");
    Check(noticeRows?.Length==2&&notices.Contains("relationship_invite")&&notices.Contains("Pending business"),"Pending invitation is now a separate own notification");
    var bookingPath=operationsRoot+$"/customer/businesses/{allowedBusiness}/bookings";
    Check((await client.GetAsync(operationsRoot+$"/customer/businesses/{allowedBusiness}/booking-options")).IsSuccessStatusCode,"Booking options authorized");
    var bookingBody=new{serviceId=allowedService,date=bookingDate,start=new TimeOnly(9,0),end=new TimeOnly(10,0)};
    var booked=await client.PostAsJsonAsync(bookingPath,bookingBody);
    Check(booked.IsSuccessStatusCode,"Customer booking accepted as pending");
    var booking=await booked.Content.ReadFromJsonAsync<BusinessResult>()??throw new Exception("Missing booking ID");
    var watchPath=operationsRoot+$"/customer/businesses/{allowedBusiness}/capacity-watches";
    var watchResponse=await client.PostAsJsonAsync(watchPath,bookingBody);
    var watch=await watchResponse.Content.ReadFromJsonAsync<BusinessResult>()??throw new Exception("Watch missing.");
    Check(watchResponse.IsSuccessStatusCode,"Customer explicitly opts into capacity watch");
    Check((await client.GetStringAsync(watchPath)).Contains(watch.Id.ToString()),"Customer sees own watch");
    Check((await client.PostAsJsonAsync(watchPath+$"/{watch.Id}/stop",new{})).IsSuccessStatusCode,"Customer can stop watch");
    var bookingRead = await client.GetStringAsync(bookingPath);
    Check(bookingRead.Contains("Synthetic service")&&!bookingRead.Contains("customerName"),"Customer booking label without customer identifier");
    Check((await client.PostAsJsonAsync(bookingPath,bookingBody)).StatusCode==HttpStatusCode.Conflict,"Duplicate booking denied");
    Check((await client.PostAsJsonAsync(operationsRoot+$"/customer/businesses/{pendingBusiness}/bookings",bookingBody)).StatusCode==HttpStatusCode.NotFound,"Pending relationship cannot book");
    var qrResponse=await client.PostAsJsonAsync(operationsRoot+$"/customer/businesses/{allowedBusiness}/check-in/issue",new{});
    var qr=await qrResponse.Content.ReadFromJsonAsync<CheckInGrant>()??throw new Exception("No QR grant");
    Check(qr.Code.StartsWith("pertime:v1:")&&qr.ExpiresUtc>DateTimeOffset.UtcNow,"Issued short-lived QR");
    Check((await client.PostAsJsonAsync(operationsRoot+$"/customer/businesses/{pendingBusiness}/check-in/issue",new{})).StatusCode==HttpStatusCode.NotFound,"Pending relationship QR denied");
    var preferencesPath = operationsRoot + $"/customer/businesses/{allowedBusiness}/preferences";
    var pendingPrefs = operationsRoot + $"/customer/businesses/{pendingBusiness}/preferences";
    Check((await client.PostAsJsonAsync(pendingPrefs,new {weekdays=1,enabled=true,leadDays=4})).StatusCode == HttpStatusCode.NotFound, "Pending preference writes denied");
    client.DefaultRequestHeaders.Remove("X-PerTime-Identity");
    Check((await client.PostAsJsonAsync(preferencesPath,new {weekdays=1,enabled=true,leadDays=4})).StatusCode == HttpStatusCode.Forbidden, "Preference writes require same-origin header");
    client.DefaultRequestHeaders.Add("X-PerTime-Identity","1");
    Check((await client.PostAsJsonAsync(preferencesPath,new {weekdays=128,enabled=true,leadDays=4})).StatusCode == HttpStatusCode.BadRequest, "Invalid weekday mask rejected");
    Check((await client.PostAsJsonAsync(preferencesPath,new {weekdays=1,enabled=false,leadDays=4})).StatusCode == HttpStatusCode.NoContent, "Preferences persisted");
    var prefs = await client.GetFromJsonAsync<DuePreferences>(preferencesPath);
    Check(prefs is {Weekdays:1, Enabled:false, LeadDays:4}, "Read persisted preferences");
    Check(prefs?.SmsEnabled==false,"External SMS defaults to opted out");
    Check((await client.PostAsJsonAsync(preferencesPath,new{weekdays=1,enabled=true,leadDays=4,smsEnabled=true})).StatusCode==HttpStatusCode.NoContent,"Explicit SMS opt-in saved");
    Check((await client.GetFromJsonAsync<DuePreferences>(preferencesPath))?.SmsEnabled==true,"External SMS opt-in read");
    Check((await client.PostAsJsonAsync(preferencesPath,new{weekdays=1,enabled=false,leadDays=4})).StatusCode==HttpStatusCode.NoContent,"Disabling reminders succeeds");
    Check((await client.GetFromJsonAsync<DuePreferences>(preferencesPath))?.SmsEnabled==false,"Disabling reminders clears SMS opt-in");

    var visitId = System.Text.Json.JsonDocument.Parse(permittedVisits).RootElement[0].GetProperty("id").GetGuid();
    var overridePath = operationsRoot + $"/customer/businesses/{allowedBusiness}/visits/{visitId}/due-date";
    var nextDue = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(45);
    Check((await client.PostAsJsonAsync(overridePath,new {overrideDate=nextDue})).StatusCode == HttpStatusCode.NoContent, "Override persisted");
    var updatedDue = await client.GetStringAsync(operationsRoot + $"/customer/businesses/{allowedBusiness}/recurring");
    Check(updatedDue.Contains(nextDue.ToString("yyyy-MM-dd")), "Override reflected in recurring read");
    Check((await client.PostAsJsonAsync(overridePath,new {reset=true})).StatusCode == HttpStatusCode.NoContent, "Override reset without record deletion");
    Check((await client.PostAsJsonAsync(root + "/otp/verify", new { mobile, challenge.ChallengeId, code = validCode, role = "admin" })).StatusCode == HttpStatusCode.Unauthorized, "Replay denied");
    var wrongRole = await client.PostAsJsonAsync(root + "/otp/request", new { mobile = wrongRoleMobile });
    var roleChallenge = await wrongRole.Content.ReadFromJsonAsync<Challenge>() ?? throw new Exception("Missing challenge");
    Check((await client.PostAsJsonAsync(root + "/otp/verify", new { mobile = wrongRoleMobile, roleChallenge.ChallengeId, code = delivery.Take(), role = "admin" })).StatusCode == HttpStatusCode.Unauthorized, "Unassigned role denied");
    var unknown = await client.PostAsJsonAsync(root + "/otp/request", new { mobile = unknownMobile });
    var unknownChallenge = await unknown.Content.ReadFromJsonAsync<Challenge>() ?? throw new Exception("Missing challenge");
    Check((await client.PostAsJsonAsync(root + "/otp/verify", new { mobile = unknownMobile, unknownChallenge.ChallengeId, code = delivery.Take(), role = "admin" })).StatusCode == HttpStatusCode.Unauthorized, "No auto provisioning");
    client.DefaultRequestHeaders.Remove("X-PerTime-Identity");
    Check((await client.PostAsJsonAsync(root + "/logout", new { })).StatusCode == HttpStatusCode.Forbidden, "Logout requires same-origin write header");
    client.DefaultRequestHeaders.Add("X-PerTime-Identity", "1");
    Check((await client.PostAsJsonAsync(root + "/logout", new { })).StatusCode == HttpStatusCode.NoContent, "Logout");
    Check((await client.GetAsync(root + "/me")).StatusCode == HttpStatusCode.Unauthorized, "Session revoked");
    cookies.SetCookies(client.BaseAddress, cookie.Split(';')[0] + "; Path=/; Secure");
    Check((await client.GetAsync(root + "/me")).StatusCode == HttpStatusCode.Unauthorized, "Revoked cookie cannot be replayed");
    const string registrationMobile = "09000000004";
    var registration = await client.PostAsJsonAsync(root + "/otp/request", new { mobile = registrationMobile });
    var registerChallenge = await registration.Content.ReadFromJsonAsync<Challenge>() ?? throw new Exception("Registration challenge missing");
    var registerCode = delivery.Take();
    var invalid = registerCode == "0000" ? "0001" : "0000";
    Check((await client.PostAsJsonAsync(root + "/customer/register", new { mobile = registrationMobile, registerChallenge.ChallengeId, code = invalid, displayName = "Synthetic registration" })).StatusCode == HttpStatusCode.Unauthorized, "Registration requires valid OTP");
    Check((await client.PostAsJsonAsync(root + "/customer/register", new { mobile = registrationMobile, registerChallenge.ChallengeId, code = registerCode, displayName = "Synthetic registration", role = "admin" })).IsSuccessStatusCode, "Explicit customer registration");
    var profile = await client.GetFromJsonAsync<Profile>(root + "/me");
    Check(profile?.Role == "customer", "Registration ignores unchecked requested role");
    Check((await client.PostAsJsonAsync(root + "/customer/register", new { mobile = registrationMobile, registerChallenge.ChallengeId, code = registerCode, displayName = "Synthetic registration" })).StatusCode == HttpStatusCode.Unauthorized, "Registration OTP replay denied");
    const string ownerMobile = "09000000005";
    var ownerChallengeResponse = await client.PostAsJsonAsync(root + "/otp/request", new { mobile = ownerMobile });
    var ownerChallenge = await ownerChallengeResponse.Content.ReadFromJsonAsync<Challenge>() ?? throw new Exception("Owner challenge missing");
    Check((await client.PostAsJsonAsync(root + "/otp/verify", new { mobile = ownerMobile, ownerChallenge.ChallengeId, code = delivery.Take(), role = "provider" })).IsSuccessStatusCode, "Owner login");
    var owned = await client.GetFromJsonAsync<BusinessResult[]>(operationsRoot + "/provider/businesses");
    Check(owned?.Length == 1 && owned[0].Id == allowedBusiness && owned[0].CategoryName=="Synthetic category", "Provider sees only owned businesses with real category");
    var png=Raster(1400,700,SKEncodedImageFormat.Png);
    Check((await client.PostAsync(operationsRoot+$"/provider/businesses/{otherBusiness}/photo",ImageContent(png,"image/png"))).StatusCode==HttpStatusCode.NotFound,"Foreign provider upload denied");
    Check((await client.GetAsync(operationsRoot+$"/provider/businesses/{otherBusiness}/photo")).StatusCode==HttpStatusCode.NotFound,"Foreign provider read denied");
    client.DefaultRequestHeaders.Remove("X-PerTime-Identity");
    Check((await client.PostAsync(ownerPhotoPath,ImageContent(png,"image/png"))).StatusCode==HttpStatusCode.Forbidden,"Photo write header required");
    client.DefaultRequestHeaders.Add("X-PerTime-Identity","1");
    Check((await client.PostAsync(ownerPhotoPath,ImageContent("<svg/>"u8.ToArray(),"image/svg+xml"))).StatusCode==HttpStatusCode.UnsupportedMediaType,"Active SVG not accepted");
    Check((await client.PostAsync(ownerPhotoPath,ImageContent("<svg/>"u8.ToArray(),"image/png"))).StatusCode==HttpStatusCode.BadRequest,"Spoofed PNG rejected");
    Check((await client.PostAsync(ownerPhotoPath,ImageContent(new byte[4*1024*1024+1],"image/png"))).StatusCode==HttpStatusCode.RequestEntityTooLarge,"Oversized photo denied");
    Check((await client.PostAsync(ownerPhotoPath,ImageContent(Raster(4097,1,SKEncodedImageFormat.Png),"image/png"))).StatusCode==HttpStatusCode.BadRequest,"Excess image dimensions rejected");
    Check((await client.PostAsync(ownerPhotoPath,ImageContent(Raster(20,10,SKEncodedImageFormat.Jpeg),"image/jpeg"))).StatusCode==HttpStatusCode.NoContent,"Valid JPEG input normalized and saved");
    client.DefaultRequestHeaders.Remove("X-PerTime-Identity");
    Check((await client.DeleteAsync(ownerPhotoPath)).StatusCode==HttpStatusCode.Forbidden,"Photo removal requires write header");
    client.DefaultRequestHeaders.Add("X-PerTime-Identity","1");
    Check((await client.DeleteAsync(operationsRoot+$"/provider/businesses/{otherBusiness}/photo")).StatusCode==HttpStatusCode.NotFound,"Foreign provider removal denied");
    Check((await client.GetAsync(ownerPhotoPath)).IsSuccessStatusCode,"Denied deletion preserves owner photo");
    Check((await client.DeleteAsync(ownerPhotoPath)).StatusCode==HttpStatusCode.NoContent&&
        (await client.DeleteAsync(ownerPhotoPath)).StatusCode==HttpStatusCode.NoContent,"Owner photo removal is idempotent");
    Check((await client.GetAsync(ownerPhotoPath)).StatusCode==HttpStatusCode.NotFound&&
        (await client.GetFromJsonAsync<BusinessResult[]>(operationsRoot+"/provider/businesses"))?.Single().HasPhoto==false,"Removed photo bytes and presence unavailable");
    var marked=png.Concat("synthetic trailing metadata"u8.ToArray()).ToArray();
    Check((await client.PostAsync(ownerPhotoPath,ImageContent(marked,"image/png"))).StatusCode==HttpStatusCode.NoContent,"Owner valid image normalized and saved");
    var cover=await client.GetAsync(ownerPhotoPath);var coverBytes=await cover.Content.ReadAsByteArrayAsync();
    Check(cover.IsSuccessStatusCode&&cover.Content.Headers.ContentType?.MediaType=="image/jpeg"&&cover.Headers.CacheControl?.NoStore==true&&
        cover.Headers.GetValues("X-Content-Type-Options").Single()=="nosniff"&&
        !System.Text.Encoding.ASCII.GetString(coverBytes).Contains("synthetic trailing metadata"),"Normalized JPEG, no metadata, private no-store");
    using(var decoded=SKCodec.Create(new MemoryStream(coverBytes)))
      Check(decoded?.Info.Width==1024&&decoded.Info.Height==512,"Photo dimensions normalized");
    Check((await client.PostAsync(ownerPhotoPath,ImageContent(Raster(12,12,SKEncodedImageFormat.Jpeg),"image/png"))).StatusCode==HttpStatusCode.BadRequest&&
        (await client.GetByteArrayAsync(ownerPhotoPath)).SequenceEqual(coverBytes),"Invalid replacement preserves original cover");
    Check((await client.GetFromJsonAsync<BusinessResult[]>(operationsRoot+"/provider/businesses"))?.Single().HasPhoto==true,"Provider list exposes photo presence only");
    var paymentPath=operationsRoot+$"/provider/businesses/{allowedBusiness}/payments";
    Check((await client.GetAsync(paymentPath)).IsSuccessStatusCode,"Owned payment history read");
    Check((await client.GetAsync(operationsRoot+$"/provider/businesses/{otherBusiness}/payments")).StatusCode==HttpStatusCode.NotFound,"Foreign payment history denied");
    Check((await client.PostAsJsonAsync(paymentPath,new{amountRial=1000})).StatusCode==HttpStatusCode.MethodNotAllowed,"Unconfigured gateway has no payment mutation endpoint");
    Check((await client.GetAsync(operationsRoot + $"/provider/businesses/{otherBusiness}/customers")).StatusCode == HttpStatusCode.NotFound, "Cross-business lookup denied");
    var ownedCustomers=await client.GetStringAsync(operationsRoot+$"/provider/businesses/{allowedBusiness}/customers");
    var ownCustomerId=System.Text.Json.JsonDocument.Parse(ownedCustomers).RootElement[0].GetProperty("id").GetGuid();
    var createVisitBody=new{requestId=Guid.NewGuid(),clientId=ownCustomerId,serviceId=allowedService,date=DateOnly.FromDateTime(DateTime.UtcNow),note="HTTP synthetic private note",fields=Array.Empty<object>()};
    var createVisitPath=operationsRoot+$"/provider/businesses/{allowedBusiness}/customer-visits";
    var savedVisit=await client.PostAsJsonAsync(createVisitPath,createVisitBody);
    Check(savedVisit.IsSuccessStatusCode,"Actual provider visit registration");
    Check((await client.PostAsJsonAsync(createVisitPath,createVisitBody)).IsSuccessStatusCode,"Visit request retry");
    var savedHistory=await client.GetStringAsync(createVisitPath);
    Check(savedHistory.Contains("HTTP synthetic private note"),"Provider reads real saved visit");
    var providerVisits = await client.GetStringAsync(operationsRoot + $"/provider/businesses/{allowedBusiness}/visits");
    Check(providerVisits.Contains("Private provider note"), "Owner can see own granted customer visit");
    Check((await PanelRequest(client,HttpMethod.Get,operationsRoot + "/customer/businesses","provider")).StatusCode == HttpStatusCode.Forbidden, "Provider session cannot use customer endpoints");
    Check((await PanelRequest(client,HttpMethod.Get,explore,"provider")).StatusCode==HttpStatusCode.Forbidden,"Discovery requires customer role");
    Check((await client.PostAsJsonAsync(operationsRoot+$"/provider/businesses/{allowedBusiness}/booking-capacity",new{capacity=2})).StatusCode==HttpStatusCode.NoContent,"Provider capacity saved");
    Check((await client.PostAsJsonAsync(operationsRoot+$"/provider/businesses/{otherBusiness}/booking-capacity",new{capacity=2})).StatusCode==HttpStatusCode.NotFound,"Cross-tenant capacity denied");
    Check((await client.PostAsJsonAsync(operationsRoot+$"/provider/businesses/{allowedBusiness}/bookings/{booking.Id}/status",new{status="accepted"})).IsSuccessStatusCode,"Provider accepts booking");
    var providerBookingRead = await client.GetStringAsync(operationsRoot+$"/provider/businesses/{allowedBusiness}/bookings");
    Check(providerBookingRead.Contains("Synthetic service")&&providerBookingRead.Contains("Synthetic account")&&providerBookingRead.Contains("accepted"),"Provider booking labels and status");
    var bookedEditPath=operationsRoot+$"/provider/businesses/{allowedBusiness}/services/{allowedService}";
    var forbiddenRename=await client.PostAsJsonAsync(bookedEditPath,new{name="Synthetic renamed booking",intervalDays=31});
    Check(forbiddenRename.StatusCode==HttpStatusCode.Conflict&&(await forbiddenRename.Content.ReadAsStringAsync()).Contains("booking_history"),"Provider booked service name protected");
    Check((await client.PostAsJsonAsync(bookedEditPath,new{name="Synthetic service",intervalDays=31})).IsSuccessStatusCode,"Booked service interval can change for future visits");
    Check((await client.GetStringAsync(operationsRoot+$"/provider/businesses/{allowedBusiness}/bookings")).Contains("Synthetic service"),"Booking name preserved");


    var schedulePath=operationsRoot+$"/provider/businesses/{allowedBusiness}/work-schedule";
    var savedSchedule=await client.GetFromJsonAsync<WorkSchedule>(schedulePath)??throw new Exception("Schedule unavailable.");
    Check((await client.PostAsJsonAsync(schedulePath,savedSchedule with {Holidays=[bookingDate]})).StatusCode==HttpStatusCode.Conflict,"Schedule cannot strand booking");
    Check((await client.PostAsJsonAsync(schedulePath,savedSchedule with {Holidays=[bookingDate.AddDays(7)]})).StatusCode==HttpStatusCode.NoContent,"Schedule holiday saved");
    Check((await client.GetAsync(operationsRoot+$"/provider/businesses/{otherBusiness}/work-schedule")).StatusCode==HttpStatusCode.NotFound,"Cross-tenant schedule read denied");
    var redeemPath=operationsRoot+$"/provider/businesses/{allowedBusiness}/check-in/redeem";
    var redeemed=await client.PostAsJsonAsync(redeemPath,new{code=qr.Code});
    Check(redeemed.IsSuccessStatusCode,"Owner redeems QR");
    Check((await client.PostAsJsonAsync(redeemPath,new{code=qr.Code})).StatusCode==HttpStatusCode.NotFound,"QRCode replay denied");
    var adminRoot=operationsRoot+"/admin";
    Check((await PanelRequest(client,HttpMethod.Get,adminRoot+"/financial-report","provider")).StatusCode==HttpStatusCode.Forbidden,"Provider cannot access financial report");
    Check((await PanelRequest(client,HttpMethod.Get,adminRoot+"/summary","provider")).StatusCode==HttpStatusCode.Forbidden,"Provider cannot access admin report");
    Check((await PanelRequest(client,HttpMethod.Get,adminRoot+"/plans","provider")).StatusCode==HttpStatusCode.Forbidden,"Provider cannot access admin plans");
    Check((await client.GetAsync(operationsRoot+"/provider/plans")).IsSuccessStatusCode,"Provider reads plans");
    Check((await PanelRequest(client,HttpMethod.Post,adminRoot+"/sms-tariff","provider",new{amountRial="300"})).StatusCode==HttpStatusCode.Forbidden,"Provider cannot change tariff");
    Check((await client.GetAsync(operationsRoot+"/provider/sms-tariff")).IsSuccessStatusCode,"Provider reads tariff");
    var walletPath=operationsRoot+$"/provider/businesses/{allowedBusiness}/sms-wallet";
    var emptyWallet=await client.GetFromJsonAsync<WalletView>(walletPath);
    Check(emptyWallet?.BalanceRial=="0"&&emptyWallet.Entries.Count==0,"Actual empty wallet, no fabricated credit");
    Check((await client.GetAsync(operationsRoot+$"/provider/businesses/{otherBusiness}/sms-wallet")).StatusCode==HttpStatusCode.NotFound,"Cross-tenant wallet denied");
    Check((await client.PostAsJsonAsync(walletPath,new{amountRial=1000})).StatusCode==HttpStatusCode.MethodNotAllowed,"No manual credit route");
    var consentPath=operationsRoot+$"/provider/businesses/{allowedBusiness}/relationships";
    Check((await client.PostAsJsonAsync(consentPath,new{mobile=registrationMobile})).IsSuccessStatusCode,"Provider submits relationship request");
    var consentRead=await client.GetStringAsync(consentPath);
    Check(consentRead.Contains("pending")&&!consentRead.Contains("Synthetic registration")&&!consentRead.Contains(registrationMobile),"Pending request exposes no private profile");
    const string consentMobile="09000000007";
    var newConsent=await client.PostAsJsonAsync(consentPath,new{mobile=consentMobile});
    var consentId=await newConsent.Content.ReadFromJsonAsync<BusinessResult>()??throw new Exception("Consent request missing.");
    Check(newConsent.IsSuccessStatusCode,"Pre-registration request stored");
    var providerTicketBody=new{requestId=Guid.NewGuid(),subject="Synthetic ticket",body="Synthetic question"};
    var ticketPath=operationsRoot+"/provider/support";
    var ticketResponse=await client.PostAsJsonAsync(ticketPath,providerTicketBody);
    var ticket=await ticketResponse.Content.ReadFromJsonAsync<BusinessResult>()??throw new Exception("Ticket missing.");
    Check(ticketResponse.IsSuccessStatusCode,"Provider creates support ticket");
    Check((await client.PostAsJsonAsync(ticketPath,providerTicketBody)).IsSuccessStatusCode,"Ticket retry idempotent");
    const string adminMobile="09000000006";
    var adminChallengeResponse=await client.PostAsJsonAsync(root+"/otp/request",new{mobile=adminMobile});
    var adminChallenge=await adminChallengeResponse.Content.ReadFromJsonAsync<Challenge>()??throw new Exception("Admin challenge missing");
    Check((await client.PostAsJsonAsync(root+"/otp/verify",new{mobile=adminMobile,adminChallenge.ChallengeId,code=delivery.Take(),role="admin"})).IsSuccessStatusCode,"Admin login");
    var financialReport=await client.GetFromJsonAsync<AdminFinancialReport>(adminRoot+"/financial-report?days=7&page=1&size=1");
    Check(financialReport is {WalletBalanceRial:"0",ReservedRial:"0",SmsSettledRial:"0",SmsAttemptCount:0,VerifiedFunding.Count:0},"Admin report empty data is actual zero");
    Check((await client.GetAsync(adminRoot+"/financial-report?days=400")).StatusCode==HttpStatusCode.BadRequest,"Financial report dates bounded");
    Check((await client.GetAsync(adminRoot+"/financial-report?size=101")).StatusCode==HttpStatusCode.BadRequest,"Financial report pagination bounded");
    var adminSummary=await client.GetFromJsonAsync<AdminSummary>(adminRoot+"/summary");
    Check(adminSummary is {Businesses:3, Bookings:1, Series.Count:7},"Admin actual summary");
    var adminVisitRows=await client.GetStringAsync(adminRoot+"/records/visits");
    Check(adminVisitRows.Contains("Synthetic service")&&!adminVisitRows.Contains("Private provider note"),"Admin reports omit provider private note");
    Check((await client.GetAsync(adminRoot+"/records/users?size=101")).StatusCode==HttpStatusCode.BadRequest,"Admin paging bounded");
    client.DefaultRequestHeaders.Remove("X-PerTime-Identity");
    Check((await client.PostAsJsonAsync(adminRoot+"/categories",new{name="Forbidden write"})).StatusCode==HttpStatusCode.Forbidden,"Admin mutation without same-origin header rejected");
    Check((await client.PostAsJsonAsync(adminRoot+"/sms-tariff",new{amountRial="1234"})).StatusCode==HttpStatusCode.Forbidden,"Tariff mutation without same-origin header rejected");
    client.DefaultRequestHeaders.Add("X-PerTime-Identity","1");
    var newCategoryResponse=await client.PostAsJsonAsync(adminRoot+"/categories",new{name="HTTP synthetic catalog",defaultIntervalDays=45,updateDetails=true});
    var newCategory=await newCategoryResponse.Content.ReadFromJsonAsync<BusinessResult>()??throw new Exception("Category missing");
    Check(newCategoryResponse.IsSuccessStatusCode,"Admin category mutation");
    // Real central business administration uses the already verified owner and
    // never transfers ownership or grants a provider role during creation.
    var adminBusinessPath=adminRoot+"/businesses";
    var registrationInput=new AdminBusinessInput("Synthetic admin business",newCategory.Id,ownerMobile,"Tehran","Tehran","Synthetic address");
    Check((await PanelRequest(client,HttpMethod.Get,adminBusinessPath,"provider")).StatusCode==HttpStatusCode.Forbidden,"Provider cannot list central business administration");
    Check((await PanelRequest(client,HttpMethod.Post,adminBusinessPath,"provider",registrationInput)).StatusCode==HttpStatusCode.Forbidden,"Provider cannot create centrally");
    Check((await client.GetAsync(adminBusinessPath+"?size=101")).StatusCode==HttpStatusCode.BadRequest,"Business list paging bounded");
    Check((await client.PostAsJsonAsync(adminBusinessPath,registrationInput with {OwnerMobile=mobile})).StatusCode==HttpStatusCode.NotFound,"Customer-only account cannot be installed as provider owner");
    Check((await client.PostAsJsonAsync(adminBusinessPath,registrationInput with {OwnerMobile="09000000997"})).StatusCode==HttpStatusCode.NotFound,"Unknown provider cannot be provisioned");
    Check((await client.PostAsJsonAsync(adminBusinessPath,registrationInput with {CategoryId=Guid.NewGuid()})).StatusCode==HttpStatusCode.BadRequest,"Unknown category fails");
    var competing=await Task.WhenAll(client.PostAsJsonAsync(adminBusinessPath,registrationInput),client.PostAsJsonAsync(adminBusinessPath,registrationInput));
    Check(competing.Count(r=>r.IsSuccessStatusCode)==1&&competing.Count(r=>r.StatusCode==HttpStatusCode.Conflict)==1,"Concurrent duplicate owner/name is rejected");
    var registered=await competing.Single(r=>r.IsSuccessStatusCode).Content.ReadFromJsonAsync<BusinessResult>()??throw new Exception("Central business missing.");
    var registeredPath=adminBusinessPath+"/"+registered.Id;
    var registeredRow=(await client.GetFromJsonAsync<AdminBusinessRecord[]>(adminBusinessPath))!.Single(b=>b.Id==registered.Id);
    Check(registeredRow is {OwnerName:"Synthetic owner",OwnerHint:"••••0005",Status:"registered",ActiveServices:0}&&registeredRow.CategoryId==newCategory.Id,"Actual category, status and masked owner fields returned");
    var businessJson=await client.GetStringAsync(adminBusinessPath);
    Check(!businessJson.Contains(ownerMobile)&&!businessJson.Contains("+989000000005"),"Admin business list does not disclose full mobile");
    Check((await client.PostAsJsonAsync(registeredPath,registrationInput with {OwnerMobile=wrongRoleMobile})).StatusCode==HttpStatusCode.BadRequest,"Owner transfer denied");
    client.DefaultRequestHeaders.Remove("X-PerTime-Identity");
    Check((await client.PostAsJsonAsync(registeredPath,registrationInput with {OwnerMobile=null})).StatusCode==HttpStatusCode.Forbidden,"Business edit requires same-origin write header");
    client.DefaultRequestHeaders.Add("X-PerTime-Identity","1");
    var adminProviderRoot=operationsRoot+"/provider/businesses/"+registered.Id;
    var ownerList=await client.GetFromJsonAsync<BusinessResult[]>(operationsRoot+"/provider/businesses");
    Check(ownerList!.Any(b=>b.Id==registered.Id),"Registered business available to actual verified owner");
    var editInput=registrationInput with {OwnerMobile=null,Name="Synthetic central edit",City="Karaj"};
    Check((await client.PostAsJsonAsync(registeredPath,editInput)).IsSuccessStatusCode,"Admin edits business metadata");
    var createdOfferResponse=await client.PostAsJsonAsync(adminProviderRoot+"/services",new{categoryId=newCategory.Id,name="Synthetic central business service",intervalDays=30});
    var createdOffer=await createdOfferResponse.Content.ReadFromJsonAsync<BusinessResult>();
    Check(createdOfferResponse.IsSuccessStatusCode&&createdOffer is not null,"Provider manages service in admin-registered business");
    Check((await client.GetFromJsonAsync<AdminBusinessRecord[]>(adminBusinessPath))!.Single(b=>b.Id==registered.Id).ActiveServices==1,"Actual active service count updated");
    Check((await client.PostAsJsonAsync(adminBusinessPath+"/"+allowedBusiness,editInput)).StatusCode==HttpStatusCode.Conflict,"Existing active visit/booking service prevents incompatible category edit");

    var childCategoryResponse=await client.PostAsJsonAsync(adminRoot+"/categories",new{name="HTTP synthetic child",parentId=newCategory.Id,defaultIntervalDays=21,updateDetails=true});
    var childCategory=await childCategoryResponse.Content.ReadFromJsonAsync<BusinessResult>()??throw new Exception("Child category missing");
    Check(childCategoryResponse.IsSuccessStatusCode,"Admin creates child category");
    Check((await client.PostAsJsonAsync(registeredPath,editInput with {CategoryId=childCategory.Id})).StatusCode==HttpStatusCode.Conflict,"Active incompatible service blocks category switch");
    Check((await client.PostAsJsonAsync(adminProviderRoot+"/services/"+createdOffer!.Id+"/active",new{isActive=false})).IsSuccessStatusCode,"Provider explicitly archives service");
    Check((await client.PostAsJsonAsync(registeredPath,editInput with {CategoryId=childCategory.Id})).IsSuccessStatusCode,"Admin switches category without deleting inactive service");
    var editedRow=(await client.GetFromJsonAsync<AdminBusinessRecord[]>(adminBusinessPath))!.Single(b=>b.Id==registered.Id);
    Check(editedRow is {Name:"Synthetic central edit",City:"Karaj",OwnerHint:"••••0005",ActiveServices:0}&&editedRow.CategoryId==childCategory.Id,"Edited metadata persists with same owner");
    Check((await client.GetFromJsonAsync<ProviderServiceManagementView[]>(adminProviderRoot+"/service-catalog"))!.Any(s=>s.Id==createdOffer.Id&&!s.IsActive),"Inactive offer remains available in historical catalog");
    Check((await client.GetStringAsync(adminRoot+"/records/visits")).Contains("Synthetic service"),"Earlier visits remain after central operations");

    Check((await client.PostAsJsonAsync(adminRoot+"/categories/"+newCategory.Id,new{name="HTTP synthetic catalog",parentId=childCategory.Id,defaultIntervalDays=45,updateDetails=true})).StatusCode==HttpStatusCode.BadRequest,"Admin category cycle denied");
    var newFieldResponse=await client.PostAsJsonAsync(adminRoot+"/fields",new{categoryId=newCategory.Id,label="Synthetic field",type="select",required=true,options=new[]{"A","B"}});
    var newField=await newFieldResponse.Content.ReadFromJsonAsync<BusinessResult>()??throw new Exception("Field missing");
    Check(newFieldResponse.IsSuccessStatusCode,"Admin field mutation");
    Check((await client.PostAsJsonAsync(adminRoot+"/fields/"+newField.Id,new{categoryId=newCategory.Id,label="Synthetic field",type="select",required=false,options=new[]{"A","C"}})).IsSuccessStatusCode,"Admin versioned field update");
    Check((await client.PostAsJsonAsync(adminRoot+"/reminder-default",new{days=4})).IsSuccessStatusCode,"Admin saves default configured lead");
    Check((await client.PostAsJsonAsync(adminRoot+"/services/"+allowedService,new{name="Synthetic service revision",intervalDays=45})).IsSuccessStatusCode,"Admin edits service");
    var planResponse=await client.PostAsJsonAsync(adminRoot+"/plans",new{name="Synthetic monthly",durationDays=30,priceRial=1000,isActive=true});
    var plan=await planResponse.Content.ReadFromJsonAsync<BusinessResult>()??throw new Exception("Plan missing.");
    Check(planResponse.IsSuccessStatusCode&&plan.Id!=Guid.Empty,"Admin creates plan");
    var grantBody=new{planId=plan.Id,requestId=Guid.NewGuid()};
    var grantsPath=adminRoot+$"/businesses/{allowedBusiness}/subscriptions";
    Check((await client.PostAsJsonAsync(grantsPath,grantBody)).IsSuccessStatusCode,"Admin grants entitlement");
    Check((await client.PostAsJsonAsync(grantsPath,grantBody)).IsSuccessStatusCode,"Identical grant retry");
    var subscriptions=await client.GetFromJsonAsync<SubscriptionView[]>(grantsPath);
    Check(subscriptions?.Length==1&&subscriptions[0].State=="active","Single active subscription");
    var centralTicket=adminRoot+$"/support/{ticket.Id}";
    Check((await client.GetAsync(centralTicket)).IsSuccessStatusCode,"Central admin sees ticket");
    Check((await client.PostAsJsonAsync(centralTicket+"/messages",new{requestId=Guid.NewGuid(),body="Central reply"})).IsSuccessStatusCode,"Admin replies");
    Check((await client.PostAsJsonAsync(centralTicket+"/status",new{state="resolved"})).IsSuccessStatusCode,"Admin resolves");
    Check((await client.PostAsJsonAsync(adminRoot+"/sms-tariff",new{amountRial="0"})).StatusCode==HttpStatusCode.BadRequest,"Zero tariff rejected");
    Check((await client.PostAsJsonAsync(adminRoot+"/sms-tariff",new{amountRial="1234"})).IsSuccessStatusCode,"Admin saves real tariff");
    Check((await client.GetStringAsync(adminRoot+"/sms-tariff")).Contains("1234"),"Admin reads persisted tariff");
    var adminWallet=await client.GetFromJsonAsync<WalletView>(adminRoot+$"/businesses/{allowedBusiness}/sms-wallet");
    Check(adminWallet?.BalanceRial=="0","Admin sees actual wallet balance");
    Check((await client.PostAsJsonAsync(adminRoot+$"/businesses/{allowedBusiness}/sms-wallet",new{amountRial=1000})).StatusCode==HttpStatusCode.MethodNotAllowed,"Admin cannot manually credit wallet");
    var consentChallengeResponse=await client.PostAsJsonAsync(root+"/otp/request",new{mobile=consentMobile});
    var consentChallenge=await consentChallengeResponse.Content.ReadFromJsonAsync<Challenge>()??throw new Exception("Consent customer challenge missing");
    Check((await client.PostAsJsonAsync(root+"/customer/register",new{mobile=consentMobile,consentChallenge.ChallengeId,code=delivery.Take(),displayName="Synthetic consenting user"})).IsSuccessStatusCode,"Consent customer registered");
    var customerConsentPath=operationsRoot+"/customer/relationships";
    Check((await client.GetStringAsync(customerConsentPath)).Contains(consentId.Id.ToString()),"Customer finds pending request");
    var membershipInbox=await client.GetStringAsync(notesPath);
    Check(membershipInbox.Contains("relationship_invite"),"Own pending invitation becomes visible on regular notification GET");
    Check((await client.GetStringAsync(notesPath))==membershipInbox,"Repeated notification list does not duplicate invitation");
    Check((await PanelRequest(client,HttpMethod.Get,operationsRoot+"/provider/notifications","customer")).StatusCode==HttpStatusCode.Forbidden,"Customer session cannot use provider inbox");
    Check((await client.GetAsync(customerPhotoPath)).StatusCode==HttpStatusCode.NotFound,"Pending photo hidden even after owner upload");
    Check((await client.PostAsJsonAsync(customerConsentPath+$"/{consentId.Id}/decision",new{state="granted"})).IsSuccessStatusCode,"Customer explicitly grants consent");
    Check((await client.GetStringAsync(operationsRoot+"/customer/businesses")).Contains(allowedBusiness.ToString()),"Granted relationship appears");
    Check((await client.GetStringAsync(notesPath)).Contains("relationship_customer_granted"),"Customer acceptance receipt reaches regular inbox");
    Check((await client.GetByteArrayAsync(customerPhotoPath)).SequenceEqual(coverBytes),"Customer with active consent reads exact normalized photo");
    Check((await client.PostAsJsonAsync(customerConsentPath+$"/{consentId.Id}/decision",new{state="revoked"})).IsSuccessStatusCode,"Customer revokes consent");
    Check(!(await client.GetStringAsync(operationsRoot+"/customer/businesses")).Contains(allowedBusiness.ToString()),"Revoked relationship hides data");
    Check((await client.GetAsync(customerPhotoPath)).StatusCode==HttpStatusCode.NotFound,"Revocation immediately denies photo refetch");
    Check((await client.GetStringAsync(notesPath)).Contains("relationship_customer_revoked"),"Customer revocation receipt reaches regular inbox");

    var qrInvitePath=consentPath+"/qr/issue";
    var qrRedeemPath=customerConsentPath+"/qr/redeem";
    Check((await PanelRequest(client,HttpMethod.Post,qrInvitePath,"customer",new{})).StatusCode==HttpStatusCode.Forbidden,"Customer cannot issue business invitation QR");
    Check((await PanelRequest(client,HttpMethod.Post,operationsRoot+$"/provider/businesses/{otherBusiness}/relationships/qr/issue","provider",new{})).StatusCode==HttpStatusCode.NotFound,"Foreign business invitation QR denied");
    var qrInviteResponse=await PanelRequest(client,HttpMethod.Post,qrInvitePath,"provider",new{});
    var inviteCode=await qrInviteResponse.Content.ReadFromJsonAsync<MembershipInviteGrant>()??throw new Exception("Missing invite grant.");
    Check(qrInviteResponse.IsSuccessStatusCode&&MembershipInviteCode.Valid(inviteCode.Code),"Provider issues opaque membership QR");
    Check((await PanelRequest(client,HttpMethod.Post,qrRedeemPath,"customer",new{code=qr.Code})).StatusCode==HttpStatusCode.NotFound,"Check-in code cannot redeem invitation");

    Check((await PanelRequest(client,HttpMethod.Post,qrRedeemPath,"provider",new{code=inviteCode.Code})).StatusCode==HttpStatusCode.Forbidden,"Provider cannot scan customer invitation");
    Check((await PanelRequest(client,HttpMethod.Post,qrRedeemPath,"customer",new{code=inviteCode.Code})).StatusCode==HttpStatusCode.Conflict,"QR cannot reopen revoked relationship");
    Check((await client.GetAsync(operationsRoot+$"/customer/support/{ticket.Id}")).StatusCode==HttpStatusCode.NotFound,"Other customer cannot access provider ticket");
    const string providerSignup="09000000008";
    var newProviderChallengeResponse=await client.PostAsJsonAsync(root+"/otp/request",new{mobile=providerSignup});
    var providerChallenge=await newProviderChallengeResponse.Content.ReadFromJsonAsync<Challenge>()??throw new Exception("Provider challenge missing.");
    Check((await client.PostAsJsonAsync(root+"/provider/register",new{mobile=providerSignup,providerChallenge.ChallengeId,code=delivery.Take(),displayName="Synthetic new provider",role="admin"})).IsSuccessStatusCode,"Explicit provider registration");
    Check(await (await PanelRequest(client,HttpMethod.Get,root+"/me","provider")).Content.ReadFromJsonAsync<Profile>() is {Role:"provider"},"Provider registration cannot grant admin");
    var businessCreate=operationsRoot+"/provider/businesses/profile";
    var newProfile=new{requestId=Guid.NewGuid(),firstName="Synthetic",lastName="Provider",name="Synthetic new store",province="Tehran",city="Tehran",address="Synthetic address"};
    var newStoreResponse=await client.PostAsJsonAsync(businessCreate,newProfile);
    var newStore=await newStoreResponse.Content.ReadFromJsonAsync<BusinessResult>()??throw new Exception("New business ID missing");
    Check(newStoreResponse.IsSuccessStatusCode,"Provider business creation");
    Check((await client.PostAsJsonAsync(operationsRoot+$"/provider/businesses/{newStore.Id}/category",new{categoryId=newCategory.Id})).IsSuccessStatusCode,"Provider category selection");
    Check((await client.PostAsJsonAsync(operationsRoot+$"/provider/businesses/{newStore.Id}/services",new{categoryId=newCategory.Id,name="Synthetic owned service",intervalDays=30})).IsSuccessStatusCode,"Provider adds service");
    Check((await client.PostAsJsonAsync(operationsRoot+$"/provider/businesses/{newStore.Id}/services",new{categoryId=newCategory.Id,name="Synthetic default service"})).IsSuccessStatusCode,"Provider adds service using configured default");
    var offeredRoot=operationsRoot+$"/provider/businesses/{newStore.Id}";

    var newQrResponse=await PanelRequest(client,HttpMethod.Post,offeredRoot+"/relationships/qr/issue","provider",new{});
    var newInvite=await newQrResponse.Content.ReadFromJsonAsync<MembershipInviteGrant>()??throw new Exception("Missing new invite grant.");
    var qrClaim=await PanelRequest(client,HttpMethod.Post,qrRedeemPath,"customer",new{code=newInvite.Code});
    var qrClaimed=await qrClaim.Content.ReadFromJsonAsync<BusinessResult>()??throw new Exception("Missing QR membership.");
    var qrMembershipList=await (await PanelRequest(client,HttpMethod.Get,customerConsentPath,"customer")).Content.ReadAsStringAsync();
    var qrCustomerBusinesses=await (await PanelRequest(client,HttpMethod.Get,operationsRoot+"/customer/businesses","customer")).Content.ReadAsStringAsync();
    Check(qrClaim.IsSuccessStatusCode&&qrMembershipList.Contains(qrClaimed.Id.ToString())&&!qrCustomerBusinesses.Contains(newStore.Id.ToString()),"QR registers pending relationship without granting access");
    Check((await (await PanelRequest(client,HttpMethod.Get,notesPath,"customer")).Content.ReadAsStringAsync()).Contains("relationship_invite"),"QR membership notification visible to customer");
    Check((await PanelRequest(client,HttpMethod.Post,qrRedeemPath,"customer",new{code=newInvite.Code})).StatusCode==HttpStatusCode.NotFound,"Membership QR replay denied");
    Check((await PanelRequest(client,HttpMethod.Post,customerConsentPath+$"/{qrClaimed.Id}/decision","customer",new{state="rejected"})).IsSuccessStatusCode&&
        !(await (await PanelRequest(client,HttpMethod.Get,operationsRoot+"/customer/businesses","customer")).Content.ReadAsStringAsync()).Contains(newStore.Id.ToString()),"Explicit rejection remains private");

    var serviceCatalog=await client.GetFromJsonAsync<ProviderServiceManagementView[]>(offeredRoot+"/service-catalog")??throw new Exception("Service catalog missing");
    var offered=serviceCatalog.Single(s=>s.Name=="Synthetic owned service");
    var statePath=offeredRoot+$"/services/{offered.Id}/active";
    Check(offered.IsActive,"New service active");
    Check((await client.PostAsJsonAsync(operationsRoot+$"/provider/businesses/{allowedBusiness}/services/{offered.Id}/active",new{isActive=false})).StatusCode==HttpStatusCode.NotFound,"Foreign service status denied");
    Check((await client.PostAsJsonAsync(statePath,new{isActive=false})).IsSuccessStatusCode,"Deactivate owned service");
    Check((await client.GetFromJsonAsync<ProviderServiceView[]>(offeredRoot+"/services"))!.All(s=>s.Id!=offered.Id),"Inactive service not offered");
    Check((await client.GetFromJsonAsync<ProviderServiceManagementView[]>(offeredRoot+"/service-catalog"))!.Single(s=>s.Id==offered.Id).IsActive==false,"Inactive service retained");
    Check((await client.PostAsJsonAsync(statePath,new{isActive=true})).IsSuccessStatusCode,"Reactivate owned service");
    Check((await client.GetFromJsonAsync<ProviderServiceView[]>(offeredRoot+"/services"))!.Any(s=>s.Id==offered.Id),"Reactivated service offered");
    var newServicePath=offeredRoot+$"/services/{offered.Id}";
    Check((await client.PostAsJsonAsync(newServicePath,new{name="Synthetic edited service",intervalDays=32})).IsSuccessStatusCode,"Owner edits unbooked service");
    var ownFieldPath=newServicePath+"/fields";
    Check((await PanelRequest(client,HttpMethod.Get,ownFieldPath,"customer")).StatusCode==HttpStatusCode.Forbidden,"Customer cannot inspect provider field management");
    Check((await client.GetAsync(operationsRoot+$"/provider/businesses/{allowedBusiness}/services/{allowedService}/fields")).StatusCode==HttpStatusCode.NotFound,"Other provider field management denied");
    var fieldResponse=await client.PostAsJsonAsync(ownFieldPath,new{label="HTTP service-specific option",type="select",options=new[]{"A","B"},required=true});
    var ownField=await fieldResponse.Content.ReadFromJsonAsync<BusinessResult>();
    Check(fieldResponse.IsSuccessStatusCode&&ownField is not null,"Provider creates optional field on own service");
    var fieldView=(await client.GetFromJsonAsync<ProviderServiceFieldView[]>(ownFieldPath))!.Single();
    Check(fieldView.Id==ownField!.Id&&!fieldView.Required&&fieldView.ServiceId==offered.Id&&fieldView.IsActive,"Owner cannot turn a service-specific field into a category requirement");
    Check((await client.GetFromJsonAsync<ProviderServiceFieldView[]>(offeredRoot+"/service-visit-fields"))!.Single().Id==ownField.Id,"Only active offered service fields exposed to visit form");
    Check((await client.PostAsJsonAsync(ownFieldPath+"/"+ownField.Id+"/active",new{isActive=false})).IsSuccessStatusCode,"Owner deactivates optional field");
    Check(!(await client.GetFromJsonAsync<ProviderServiceFieldView[]>(offeredRoot+"/service-visit-fields"))!.Any(),"Inactive field excluded from new visit catalog");
    Check((await client.PostAsJsonAsync(ownFieldPath+"/"+ownField.Id+"/active",new{isActive=true})).IsSuccessStatusCode,"Owner reactivates optional field");

    Check((await client.GetAsync(operationsRoot+$"/provider/businesses/{allowedBusiness}/profile")).StatusCode==HttpStatusCode.NotFound,"Other provider profile hidden");
    var customerRequestStoreResponse=await PanelRequest(client,HttpMethod.Post,businessCreate,"provider",new{requestId=Guid.NewGuid(),firstName="Synthetic",lastName="Provider",name="Synthetic public profile",province="Tehran",city="Tehran",address="Private profile address"});
    var customerRequestStore=await customerRequestStoreResponse.Content.ReadFromJsonAsync<BusinessResult>()??throw new Exception("Customer-request fixture business missing.");
    Check(customerRequestStoreResponse.IsSuccessStatusCode,"Separate business created for customer-origin consent");
    var customerRequestBusinessRoot=operationsRoot+$"/provider/businesses/{customerRequestStore.Id}";
    Check((await PanelRequest(client,HttpMethod.Post,customerRequestBusinessRoot+"/category","provider",new{categoryId=newCategory.Id})).IsSuccessStatusCode,"Public fixture registered category");
    var publicProfileRequest=await PanelRequest(client,HttpMethod.Get,explore+"/"+customerRequestStore.Id,"customer");
    Check(publicProfileRequest.IsSuccessStatusCode&&!(await publicProfileRequest.Content.ReadAsStringAsync()).Contains("Private profile address"),"HTTP public profile denies private address");
    var customerRequestPath=customerConsentPath+"/request";
    Check((await PanelRequest(client,HttpMethod.Post,customerRequestPath,"provider",new{businessId=customerRequestStore.Id})).StatusCode==HttpStatusCode.Forbidden,"Provider cannot create customer-origin request");
    var selfRequestResponse=await PanelRequest(client,HttpMethod.Post,customerRequestPath,"customer",new{businessId=customerRequestStore.Id});
    var selfRequestId=(await selfRequestResponse.Content.ReadFromJsonAsync<BusinessResult>())?.Id??throw new Exception("Customer-origin request ID missing.");
    Check(selfRequestResponse.IsSuccessStatusCode,"Customer explicitly requests pending membership");
    using(var requestJson=System.Text.Json.JsonDocument.Parse(await selfRequestResponse.Content.ReadAsStringAsync()))
        Check(requestJson.RootElement.EnumerateObject().Select(p=>p.Name).SequenceEqual(new[]{"id"}),"HTTP response never exposes internal realtime recipient pair");
    var duplicateSelfRequest=await PanelRequest(client,HttpMethod.Post,customerRequestPath,"customer",new{businessId=customerRequestStore.Id});
    Check((await duplicateSelfRequest.Content.ReadFromJsonAsync<BusinessResult>())?.Id==selfRequestId,"HTTP retry returns same pending membership");
    Check(!(await (await PanelRequest(client,HttpMethod.Get,operationsRoot+"/customer/businesses","customer")).Content.ReadAsStringAsync()).Contains(customerRequestStore.Id.ToString()),"Customer request does not activate membership");
    Check((await PanelRequest(client,HttpMethod.Post,customerConsentPath+$"/{selfRequestId}/decision","customer",new{state="granted"})).StatusCode==HttpStatusCode.Conflict,"Customer cannot approve own request");
    var providerDecision=customerRequestBusinessRoot+$"/relationships/{selfRequestId}/decision";
    Check((await PanelRequest(client,HttpMethod.Post,providerDecision,"customer",new{state="granted"})).StatusCode==HttpStatusCode.Forbidden,"Wrong role cannot approve requested membership");
    Check((await (await PanelRequest(client,HttpMethod.Get,operationsRoot+"/provider/notifications","provider")).Content.ReadAsStringAsync()).Contains("relationship_request"),"Provider receives durable request notice");
    Check((await PanelRequest(client,HttpMethod.Post,providerDecision,"provider",new{state="granted"})).IsSuccessStatusCode,"Scoped owner approves customer request");
    Check((await (await PanelRequest(client,HttpMethod.Get,operationsRoot+"/customer/businesses","customer")).Content.ReadAsStringAsync()).Contains(customerRequestStore.Id.ToString()),"Approved request activates member scope");
    Check((await (await PanelRequest(client,HttpMethod.Get,notesPath,"customer")).Content.ReadAsStringAsync()).Contains("relationship_customer_granted"),"Customer receives durable decision notice");
    Check((await PanelRequest(client,HttpMethod.Post,customerConsentPath+$"/{selfRequestId}/decision","customer",new{state="revoked"})).IsSuccessStatusCode&&
         (await PanelRequest(client,HttpMethod.Post,customerRequestPath,"customer",new{businessId=customerRequestStore.Id})).StatusCode==HttpStatusCode.Conflict,"Revoked customer membership never reopens");
    Check(app.Services.GetService<ISmsStatusLookup>() is null,"Live SMS status transport disabled by default");
    var deliveryId=Guid.NewGuid();long localId;
    await using(var seeded=app.Services.CreateAsyncScope())
    {
        var operations=seeded.ServiceProvider.GetRequiredService<OperationsDbContext>();
        var recipientId=await operations.Notifications.Where(n=>n.Id==ownNotification).Select(n=>n.RecipientAccountId).SingleAsync();
        var receipt=new VerifiedWalletPayment{Id=Guid.NewGuid(),BusinessId=allowedBusiness,Gateway="synthetic-verifier",Reference="fixture-reconciliation-worker",AmountRial=1000,VerifiedUtc=DateTimeOffset.UtcNow};
        operations.VerifiedWalletPayments.Add(receipt);await operations.SaveChangesAsync();
        Check((await seeded.ServiceProvider.GetRequiredService<SmsWallet>().CreditVerifiedPaymentAsync(receipt.Id,default)).Outcome==WalletOutcome.Saved,"Synthetic status worker wallet receipt");
        var prior=new SmsDelivery{Id=deliveryId,NotificationId=ownNotification,BusinessId=allowedBusiness,RecipientAccountId=recipientId,ChargeRial=300,State="unknown",CreatedUtc=DateTimeOffset.UtcNow.AddMinutes(-3)};
        operations.SmsDeliveries.Add(prior);await operations.SaveChangesAsync();localId=prior.LocalId;
    }
    var fakeLookup=new FakeStatusLookup(localId);
    var worker=new SmsReconciliationWorker(app.Services.GetRequiredService<IServiceScopeFactory>(),fakeLookup,
        new(DateTimeOffset.UtcNow.AddDays(-1),60),Microsoft.Extensions.Logging.Abstractions.NullLogger<SmsReconciliationWorker>.Instance);
    await worker.RunPassAsync(default);await worker.RunPassAsync(default);
    await using(var confirmed=app.Services.CreateAsyncScope())
    {
        var operations=confirmed.ServiceProvider.GetRequiredService<OperationsDbContext>();
        var row=await operations.SmsDeliveries.AsNoTracking().SingleAsync(s=>s.Id==deliveryId);
        Check(fakeLookup.Calls==1&&row.State=="accepted"&&row.LastStatusCode==10&&
            await operations.SmsWalletEntries.CountAsync(x=>x.SourceId==deliveryId)==1,"Actual worker checks and resolves a held debit only once");
    }
    Console.WriteLine("Reconciliation service pass with fake status transport and PostgreSQL passed; no outbound send.");
    Console.WriteLine("HTTPS authentication, registration, booking, schedule, QR, subscription, wallet, consent, support and provider onboarding checks passed.");
}
finally { await app.StopAsync(); }

// Separate host and disposable database verify temporary local-auth behavior without
// touching the Production-shaped regression database or requiring an SMS adapter.
var sandboxConnection=Environment.GetEnvironmentVariable("PERTIME_AUTH_SANDBOX_TEST_CONNECTION")
    ?? throw new InvalidOperationException("Set a dedicated sandbox-auth test PostgreSQL connection.");
var parsedSandbox=new NpgsqlConnectionStringBuilder(sandboxConnection);
if(parsedSandbox.Host!="127.0.0.1"||parsedSandbox.Database is null||
    !parsedSandbox.Database.StartsWith("pertime_sandbox_",StringComparison.Ordinal))
    throw new InvalidOperationException("Only a dedicated disposable loopback sandbox-auth database is permitted.");
await using(var sandboxIdentityDb=new IdentityDbContext(new DbContextOptionsBuilder<IdentityDbContext>().UseNpgsql(sandboxConnection).Options))
    await sandboxIdentityDb.Database.MigrateAsync();
await using(var sandboxOperationsDb=new OperationsDbContext(OperationsDbContext.Configure(new(),sandboxConnection).Options))
{
    await sandboxOperationsDb.Database.MigrateAsync();
    var administrator=new Account{Id=Guid.NewGuid(),Mobile="+989000000006",DisplayName="Synthetic sandbox administrator",CreatedUtc=DateTimeOffset.UtcNow};
    sandboxOperationsDb.Accounts.Add(administrator);
    sandboxOperationsDb.AccountRoles.Add(new AccountRole{AccountId=administrator.Id,Role="admin"});
    await sandboxOperationsDb.SaveChangesAsync();
}
var sandboxBuilder=WebApplication.CreateBuilder(new WebApplicationOptions{EnvironmentName="Staging"});
sandboxBuilder.Logging.ClearProviders();
var sandboxUsername=Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
var sandboxPassword=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
sandboxBuilder.Configuration["ConnectionStrings:PerTime"]=sandboxConnection;
sandboxBuilder.Configuration["Identity:OtpKey"]=Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
sandboxBuilder.Configuration["Identity:SandboxEnabled"]="true";
sandboxBuilder.Configuration["Identity:SandboxAdminUsername"]=sandboxUsername;
sandboxBuilder.Configuration["Identity:SandboxAdminPassword"]=sandboxPassword;
sandboxBuilder.Configuration["Identity:SandboxAdminMobile"]="09000000006";
foreach(var flag in new[]{"Kavenegar:OtpEnabled","Kavenegar:ReminderEnabled","Kavenegar:ReconciliationEnabled","Workspace:Enabled","Demo:Enabled"})
    sandboxBuilder.Configuration[flag]="false";

Check(SandboxAuthenticationConfiguration.Configure(sandboxBuilder.Configuration,sandboxBuilder.Environment) is {AdminPasswordEnabled:true},
    "Explicit isolated Staging sandbox configuration accepted");
sandboxBuilder.Environment.EnvironmentName="Production";
CheckRejected(()=>SandboxAuthenticationConfiguration.Configure(sandboxBuilder.Configuration,sandboxBuilder.Environment),"Production sandbox authentication rejected");
sandboxBuilder.Environment.EnvironmentName="Staging";
foreach(var flag in new[]{"Kavenegar:OtpEnabled","Kavenegar:ReminderEnabled","Kavenegar:ReconciliationEnabled","Workspace:Enabled","Demo:Enabled"})
{
    sandboxBuilder.Configuration[flag]="true";
    CheckRejected(()=>SandboxAuthenticationConfiguration.Configure(sandboxBuilder.Configuration,sandboxBuilder.Environment),"Mixed sandbox/external or legacy workspace configuration rejected");
    sandboxBuilder.Configuration[flag]="false";
}
sandboxBuilder.Configuration["ConnectionStrings:PerTime"]="Host=example.invalid;Database=pertime_test_auth";
CheckRejected(()=>SandboxAuthenticationConfiguration.Configure(sandboxBuilder.Configuration,sandboxBuilder.Environment),"Non-loopback DB rejected");
sandboxBuilder.Configuration["ConnectionStrings:PerTime"]="Host=127.0.0.1;Database=pertime_live";
CheckRejected(()=>SandboxAuthenticationConfiguration.Configure(sandboxBuilder.Configuration,sandboxBuilder.Environment),"Non-isolated DB rejected");
sandboxBuilder.Configuration["ConnectionStrings:PerTime"]="Host=127.0.0.1;Database=pertime_test_auth";
CheckRejected(()=>SandboxAuthenticationConfiguration.Configure(sandboxBuilder.Configuration,sandboxBuilder.Environment),"Production-shaped regression DB rejected");
sandboxBuilder.Configuration["ConnectionStrings:PerTime"]=sandboxConnection;
var sandboxKey=sandboxBuilder.Configuration["Identity:OtpKey"];
sandboxBuilder.Configuration["Identity:OtpKey"]=null;
CheckRejected(()=>SandboxAuthenticationConfiguration.Configure(sandboxBuilder.Configuration,sandboxBuilder.Environment),"Sandbox requires normal OTP security key");
sandboxBuilder.Configuration["Identity:OtpKey"]=sandboxKey;
sandboxBuilder.Configuration["Identity:SandboxAdminPassword"]=null;
CheckRejected(()=>SandboxAuthenticationConfiguration.Configure(sandboxBuilder.Configuration,sandboxBuilder.Environment),"Incomplete administrator credentials rejected");
sandboxBuilder.Configuration["Identity:SandboxAdminPassword"]=sandboxPassword;
sandboxBuilder.WebHost.ConfigureKestrel(k=>k.Listen(IPAddress.Loopback,0,listen=>listen.UseHttps(certificate)));
sandboxBuilder.Services.AddDbContext<OperationsDbContext>(o=>o.UseNpgsql(sandboxConnection));
sandboxBuilder.Services.AddSingleton(SandboxAuthenticationConfiguration.Configure(sandboxBuilder.Configuration,sandboxBuilder.Environment)!);
sandboxBuilder.Services.AddPerTimeRuntime(sandboxBuilder.Configuration);
var sandboxClock=new SandboxClock();
sandboxBuilder.Services.AddSingleton<TimeProvider>(sandboxClock);
await using var sandboxApp=sandboxBuilder.Build();
sandboxApp.UseAuthentication();sandboxApp.UseAuthorization();sandboxApp.UseRateLimiter();sandboxApp.MapIdentityEndpoints();
await sandboxApp.StartAsync();
try
{
    var address=sandboxApp.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
    var sandboxCookies=new CookieContainer();
    using var handler=new HttpClientHandler
    {
        CookieContainer=sandboxCookies,
        ServerCertificateCustomValidationCallback=(_,cert,_,_)=>cert?.Thumbprint==certificate.Thumbprint
    };
    using var client=new HttpClient(handler){BaseAddress=new Uri(address)};
    const string root="/api/v1/identity";
    const string firstMobile="09000000090";
    const string secondMobile="09000000091";
    var access=await client.GetAsync(root+"/access-mode");
    Check(access.Headers.CacheControl?.NoStore==true &&
        await access.Content.ReadFromJsonAsync<AccessMode>() is {TestAuthentication:true,AdminPasswordEnabled:true,IndependentSessions:true},
        "Local access-mode explicitly reports test authentication, no-store");
    Check((await client.PostAsJsonAsync(root+"/otp/request",new{mobile=firstMobile})).StatusCode==HttpStatusCode.Forbidden,
        "Sandbox OTP still requires same-origin write header");
    Check((await client.PostAsJsonAsync(root+"/admin/login",new{username=sandboxUsername,password=sandboxPassword})).StatusCode==HttpStatusCode.Forbidden,
        "Sandbox password login still requires same-origin write header");
    client.DefaultRequestHeaders.Add("X-PerTime-Identity","1");
    var foreignHost=new HttpRequestMessage(HttpMethod.Post,root+"/otp/request");
    foreignHost.Headers.Host="example.invalid";foreignHost.Content=JsonContent.Create(new{mobile=firstMobile});
    Check((await client.SendAsync(foreignHost)).StatusCode==HttpStatusCode.Forbidden,"Sandbox rejects non-local HTTP host");
    using var foreignOrigin=new HttpRequestMessage(HttpMethod.Post,root+"/otp/request");
    foreignOrigin.Headers.Add("Origin","https://example.invalid");
    foreignOrigin.Content=JsonContent.Create(new{mobile=firstMobile});
    Check((await client.SendAsync(foreignOrigin)).StatusCode==HttpStatusCode.Forbidden,"Sandbox rejects foreign browser origin");
    using var wrongPassword=await client.PostAsJsonAsync(root+"/admin/login",new{username=sandboxUsername,password="wrong"});
    Check(wrongPassword.StatusCode==HttpStatusCode.Unauthorized,"Wrong admin password denied");
    using var adminLogin=await client.PostAsJsonAsync(root+"/admin/login",new{username=sandboxUsername,password=sandboxPassword});
    Check(adminLogin.IsSuccessStatusCode && await adminLogin.Content.ReadFromJsonAsync<SandboxIdentity>() is {Role:"admin"},
        "Configured credentials sign in existing administrator");
    var adminCookie=adminLogin.Headers.GetValues("Set-Cookie").Single();
    Check(adminCookie.Contains("__Host-pertime-session-admin=")&&adminCookie.Contains("httponly",StringComparison.OrdinalIgnoreCase)&&adminCookie.Contains("secure",StringComparison.OrdinalIgnoreCase)&&
        adminCookie.Contains("samesite=strict",StringComparison.OrdinalIgnoreCase),"Admin password login issues secure session cookie");
    Check(await client.GetFromJsonAsync<Profile>(root+"/me") is {Role:"admin"},"Administrator server-side session authenticated");
    Check((await client.PostAsync(root+"/logout",null)).IsSuccessStatusCode,"Admin logout");
    Check((await client.GetAsync(root+"/me")).StatusCode==HttpStatusCode.Unauthorized,"Admin session revoked");

    var firstChallenge=await IssueTestOtp(client,root,firstMobile);
    Check((await client.PostAsJsonAsync(root+"/otp/request",new{mobile="+989000000090"})).StatusCode==HttpStatusCode.TooManyRequests,
        "Identical canonical mobile is subject to resend cooldown");
    Check((await client.PostAsJsonAsync(root+"/otp/verify",new{mobile=firstMobile,firstChallenge.ChallengeId,code=firstChallenge.TestCode,role="admin"})).StatusCode==HttpStatusCode.Forbidden,
        "OTP can never self-register administrator in sandbox");
    var wrongCode=firstChallenge.TestCode=="0000"?"0001":"0000";
    Check((await client.PostAsJsonAsync(root+"/otp/verify",new{mobile=firstMobile,firstChallenge.ChallengeId,code=wrongCode,role="customer"})).StatusCode==HttpStatusCode.Unauthorized,
        "Wrong test OTP still rejected");
    var firstLogin=await client.PostAsJsonAsync(root+"/otp/verify",new{mobile=firstMobile,firstChallenge.ChallengeId,code=firstChallenge.TestCode,role="customer"});
    var firstAccount=await firstLogin.Content.ReadFromJsonAsync<SandboxIdentity>();
    Check(firstLogin.IsSuccessStatusCode&&firstAccount is {Role:"customer"},"Verified new mobile creates customer and signs in");
    Check((await client.PostAsJsonAsync(root+"/otp/verify",new{mobile=firstMobile,firstChallenge.ChallengeId,code=firstChallenge.TestCode,role="customer"})).StatusCode==HttpStatusCode.Unauthorized,
        "Test OTP cannot be replayed");
    var secondChallenge=await IssueTestOtp(client,root,secondMobile);
    var secondLogin=await client.PostAsJsonAsync(root+"/otp/verify",new{mobile=secondMobile,secondChallenge.ChallengeId,code=secondChallenge.TestCode,role="provider"});
    var secondAccount=await secondLogin.Content.ReadFromJsonAsync<SandboxIdentity>();
    Check(secondLogin.IsSuccessStatusCode&&secondAccount is {Role:"provider"}&&secondAccount.AccountId!=firstAccount!.AccountId,
        "Distinct verified mobiles create distinct accounts");
    Check((await client.GetAsync(root+"/me")).StatusCode==HttpStatusCode.Unauthorized,"An unqualified profile cannot choose between panels");
    Check((await client.PostAsync(root+"/logout",null)).StatusCode==HttpStatusCode.Unauthorized,"An unqualified logout cannot choose between panels");
    Check(await (await PanelRequest(client,HttpMethod.Get,root+"/me","customer")).Content.ReadFromJsonAsync<Profile>()
        is {Role:"customer"} customerProfile && customerProfile.AccountId==firstAccount!.AccountId,"Provider login preserves customer identity");
    Check(await (await PanelRequest(client,HttpMethod.Get,root+"/me","provider")).Content.ReadFromJsonAsync<Profile>()
        is {Role:"provider"} providerProfile && providerProfile.AccountId==secondAccount!.AccountId,"Provider server-side session authenticated");
    Check((await PanelRequest(client,HttpMethod.Get,root+"/me","customer,provider")).StatusCode==HttpStatusCode.Unauthorized,"Ambiguous panel selector gives no session");
    using var concurrentAdmin=await client.PostAsJsonAsync(root+"/admin/login",new{username=sandboxUsername,password=sandboxPassword});
    Check(concurrentAdmin.IsSuccessStatusCode,"Admin can sign in alongside the other panels");
    Check(await (await PanelRequest(client,HttpMethod.Get,root+"/me","admin")).Content.ReadFromJsonAsync<Profile>() is {Role:"admin"},"Admin role profile selected explicitly");
    Check((await PanelRequest(client,HttpMethod.Post,root+"/logout","admin")).StatusCode==HttpStatusCode.NoContent,"Admin logout affects only the admin session");
    Check((await PanelRequest(client,HttpMethod.Get,root+"/me","admin")).StatusCode==HttpStatusCode.Unauthorized,"Other roles cannot replace a logged-out administrator");
    Check((await PanelRequest(client,HttpMethod.Get,root+"/me","customer")).IsSuccessStatusCode&&
        (await PanelRequest(client,HttpMethod.Get,root+"/me","provider")).IsSuccessStatusCode,"Customer and provider survive admin logout");
    var oldProviderCookie=sandboxCookies.GetCookies(client.BaseAddress)["__Host-pertime-session-provider"]!.Value;
    await using var verifyDb=new OperationsDbContext(OperationsDbContext.Configure(new(),sandboxConnection).Options);
    Check(await verifyDb.Accounts.CountAsync(a=>a.Mobile=="+989000000090"||a.Mobile=="+989000000091")==2,
        "Real PostgreSQL stores exactly one account per mobile");
    Check(!await verifyDb.AccountRoles.AnyAsync(r=> (r.AccountId==firstAccount!.AccountId||r.AccountId==secondAccount!.AccountId)&&r.Role=="admin"),
        "Auto-registration never grants privileged role");
    // Advance only this test host's injected clock beyond the resend cooldown. Same
    // global account must be used even when another self-service role is requested.
    sandboxClock.Advance(TimeSpan.FromSeconds(61));
    var repeatedChallenge=await IssueTestOtp(client,root,"+989000000090");
    var repeatedLogin=await client.PostAsJsonAsync(root+"/otp/verify",new{mobile="+989000000090",repeatedChallenge.ChallengeId,code=repeatedChallenge.TestCode,role="provider"});
    var repeated=await repeatedLogin.Content.ReadFromJsonAsync<SandboxIdentity>();
    Check(repeatedLogin.IsSuccessStatusCode&&repeated is {Role:"provider"}&&repeated.AccountId==firstAccount!.AccountId,
        "Same canonical mobile preserves global account across approved self-service roles");
    var activeProviderCookie=sandboxCookies.GetCookies(client.BaseAddress)["__Host-pertime-session-provider"]!.Value;
    sandboxCookies.SetCookies(client.BaseAddress,"__Host-pertime-session-provider="+oldProviderCookie+"; Path=/; Secure");
    Check((await PanelRequest(client,HttpMethod.Get,root+"/me","provider")).StatusCode==HttpStatusCode.Unauthorized,"Replaced same-panel session is revoked");
    Check((await PanelRequest(client,HttpMethod.Get,root+"/me","customer")).IsSuccessStatusCode,"Provider rotation does not revoke the customer");
    sandboxCookies.SetCookies(client.BaseAddress,"__Host-pertime-session-provider="+activeProviderCookie+"; Path=/; Secure");
    HttpStatusCode? limited=null;
    for(var attempt=0;attempt<12;attempt++)
    {
        using var rejected=await client.PostAsJsonAsync(root+"/admin/login",new{username=sandboxUsername,password="wrong"});
        if(rejected.StatusCode==HttpStatusCode.TooManyRequests){limited=rejected.StatusCode;break;}
        Check(rejected.StatusCode==HttpStatusCode.Unauthorized,"Repeated incorrect admin credentials rejected");
    }
    Check(limited==HttpStatusCode.TooManyRequests,"Repeated password guesses are source rate limited");
    Console.WriteLine("Isolated local sandbox authentication: actual fixture OTP without live shortcut, unique verified accounts, admin password session, role/security guards and no live shortcut passed.");
}
finally { await sandboxApp.StopAsync(); }

static async Task<HttpResponseMessage> PanelRequest(HttpClient client,HttpMethod method,string path,string panel,object? payload=null)
{
    using var request=new HttpRequestMessage(method,path);
    if(payload is not null)request.Content=JsonContent.Create(payload);
    request.Headers.Add("X-PerTime-Panel",panel);
    return await client.SendAsync(request);
}

static async Task<Challenge> IssueTestOtp(HttpClient client,string root,string mobile)
{
    using var response=await client.PostAsJsonAsync(root+"/otp/request",new{mobile});
    Check(response.IsSuccessStatusCode&&response.Headers.CacheControl?.NoStore==true,"Test OTP issue succeeds without SMS, no-store");
    var challenge=await response.Content.ReadFromJsonAsync<Challenge>();
    Check(challenge?.TestCode is {Length:4} code&&code.All(char.IsAsciiDigit),"Actual four digit test OTP in response only");
    return challenge!;
}

static void CheckRejected(Action action,string description)
{
    try { action(); }
    catch(InvalidOperationException) { return; }
    throw new InvalidOperationException(description);
}

static byte[] Raster(int width,int height,SKEncodedImageFormat format)
{
    using var surface=SKSurface.Create(new SKImageInfo(width,height));
    surface.Canvas.Clear(SKColors.Teal);
    using var image=surface.Snapshot();using var encoded=image.Encode(format,90);
    return encoded.ToArray();
}
static ByteArrayContent ImageContent(byte[] bytes,string type)
{
    var content=new ByteArrayContent(bytes);
    content.Headers.ContentType=new(type);
    return content;
}
static void Check(bool condition, string description)
{
    if (!condition) throw new InvalidOperationException(description);
}

internal sealed record Challenge(Guid ChallengeId,string? TestCode=null);
internal sealed record AccessMode(bool TestAuthentication,bool AdminPasswordEnabled,bool IndependentSessions);
internal sealed record SandboxIdentity(Guid AccountId,string Role);
internal sealed class SandboxClock : TimeProvider
{
    private DateTimeOffset now=DateTimeOffset.UtcNow;
    public override DateTimeOffset GetUtcNow()=>now;
    public void Advance(TimeSpan by)=>now+=by;
}
internal sealed record Profile(string Role, Guid AccountId);
internal sealed record ExploreCategoryResult(Guid Id,string Name);
internal sealed record ExploreResult(ExploreItemResult[] Items,bool HasMore,ExploreCategoryResult[] Categories);
internal sealed record ExploreItemResult(Guid Id,bool IsMember,bool HasPhoto,bool IsSaved,bool IsMuted);
internal sealed record BusinessResult(Guid Id,string? CategoryName,bool IsSaved=false,bool HasPhoto=false,string? MainCategoryName=null,bool IsMuted=false,double? Latitude=null,double? Longitude=null);
internal sealed record NoticeResult(Guid Id,DateTimeOffset? ReadUtc);
internal sealed class TestDelivery : IOtpDelivery
{
    private string? code;
    public Task SendAsync(IranianMobileNumber destination, string code, CancellationToken ct)
    {
        this.code = code;
        return Task.CompletedTask;
    }
    public string Take() => Interlocked.Exchange(ref code, null) ?? throw new InvalidOperationException("Missing delivery.");
}

internal sealed class FakeStatusLookup(long expected):ISmsStatusLookup
{
    public int Calls {get;private set;}
    public Task<SmsStatusObservation> LookupAsync(long localId,CancellationToken ct)
    {
        if(localId!=expected)throw new InvalidOperationException("Unexpected status lookup.");
        Calls++;return Task.FromResult(new SmsStatusObservation(localId,10,9001));
    }
}

internal sealed class KavenegarFakeHandler:HttpMessageHandler
{
    public int Calls {get;private set;}
    public bool ValidOtp {get;private set;}
    public bool ValidPlainOtp {get;private set;}
    public bool ValidReminder {get;private set;}
    public bool ValidLookup {get;private set;}
    public string? StatusBody {get;set;}
    public bool Reject {get;set;}
    public bool Unknown {get;set;}
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct)
    {
        Calls++;
        if(Unknown)throw new HttpRequestException("Synthetic failure");
        var form=await request.Content!.ReadAsStringAsync(ct);
        var path=request.RequestUri!.AbsolutePath;
        if(request.Method==HttpMethod.Post&&request.RequestUri.Host=="api.kavenegar.com"&&request.RequestUri.Scheme=="https")
        {
            if(path.EndsWith("/verify/lookup.json/"))ValidOtp=form.Contains("receptor=09000000001")&&form.Contains("token=0123")&&form.Contains("template=synthetic-template");
            if(path.EndsWith("/sms/send.json/"))ValidPlainOtp=form.Contains("receptor=09000000001")&&System.Net.WebUtility.UrlDecode(form).Contains("message=کد ورود پرتایم: 0123")&&!form.Contains("sender=")&&!form.Contains("localid=");
            if(path.EndsWith("/sms/send.json/"))ValidReminder=form.Contains("receptor=09000000001")&&form.Contains("sender=100000")&&form.Contains("localid=42")&&form.Contains("message=Synthetic+reminder");
        }
        if(path.EndsWith("/sms/statuslocalmessageid.json"))
        {
            ValidLookup=request.Method==HttpMethod.Post&&request.RequestUri.Host=="api.kavenegar.com"&&request.RequestUri.Scheme=="https"&&form=="localid=42";
            return new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(StatusBody??"{\"return\":{\"status\":200},\"entries\":[{\"localid\":\"42\",\"messageid\":123,\"status\":10}]}")};
        }
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content=new StringContent(Reject?"{\"return\":{\"status\": 400},\"entries\":[]}" :
                "{\"return\":{\"status\":200},\"entries\":[{\"messageid\":123}]}")
        };
    }
}
