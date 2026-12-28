using PerTime.Notifications.Transport;
using Microsoft.EntityFrameworkCore;
using PerTime.Operations;
using PerTime.Operations.Postgres;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

internal static class AppointmentReminderChecks
{
    internal static async Task RunAsync(string connection)
    {
        CheckEncoding();
        var date=new DateOnly(2035,5,20);var start=new TimeOnly(10,30);
        var preference=new AppointmentReminderPreference(true,3,"days",true,true);
        var due=AppointmentReminderPolicy.DueUtc(date,start,preference)??throw new Exception("Invalid due time.");
        var appointment=AppointmentReminderPolicy.AppointmentUtc(date,start)!.Value;
        if(due!=new DateTimeOffset(2035,5,17,7,0,0,TimeSpan.Zero)||
           AppointmentReminderPolicy.IsDue(date,start,preference,due.AddSeconds(-1))||
           !AppointmentReminderPolicy.IsDue(date,start,preference,due)||AppointmentReminderPolicy.IsDue(date,start,preference,appointment)||
           new AppointmentReminderPreference(true,721,"hours",false,false).IsValid||
           new AppointmentReminderPreference(false,3,"days",true,false).IsValid||
           AppointmentReminderPolicy.DueUtc(date,start,new(true,6,"hours",false,false))!=appointment.AddHours(-6))
            throw new Exception("Appointment reminder UTC/lead validation failed.");

        await using var db=new OperationsDbContext(OperationsDbContext.Configure(new(),connection).Options);
        var clock=new AdjustableClock(due.AddSeconds(-1));
        var owner=new Account{Id=Guid.NewGuid(),Mobile="+989000000082",DisplayName="Reminder test owner",CreatedUtc=clock.Now};
        var customer=new Account{Id=Guid.NewGuid(),Mobile="+989000000083",DisplayName="Reminder test customer",CreatedUtc=clock.Now};
        var other=new Account{Id=Guid.NewGuid(),Mobile="+989000000084",DisplayName="Reminder test other",CreatedUtc=clock.Now};
        var cat=new ServiceCategory{Id=Guid.NewGuid(),Name="Reminder test category"};
        var business=new Business{Id=Guid.NewGuid(),OwnerAccountId=owner.Id,CategoryId=cat.Id,Name="Reminder test business",CreatedUtc=clock.Now};
        var rel=new CustomerRelationship{Id=Guid.NewGuid(),BusinessId=business.Id,CustomerAccountId=customer.Id,Mobile=customer.Mobile,DisplayName=customer.DisplayName,ConsentState="granted",ConsentedUtc=clock.Now,CreatedUtc=clock.Now};
        var service=new BusinessService{Id=Guid.NewGuid(),BusinessId=business.Id,CategoryId=cat.Id,Name="Reminder test service",IntervalDays=30};
        var booking=new Booking{Id=Guid.NewGuid(),BusinessId=business.Id,CustomerRelationshipId=rel.Id,BusinessServiceId=service.Id,Date=date,Start=start,End=start.AddHours(1),Status="accepted",CreatedUtc=clock.Now};
        db.AddRange(owner,customer,other,cat,business,rel,service,booking,
            new AccountRole{AccountId=owner.Id,Role="provider"},new AccountRole{AccountId=customer.Id,Role="customer"},new AccountRole{AccountId=other.Id,Role="customer"});
        await db.SaveChangesAsync();db.ChangeTracker.Clear();
        var scope=new TenantScope(db);var engine=new BookingEngine(db,scope,clock);
        var store=new AppointmentReminderStore(db,engine,scope,clock);
        if(await store.ReadAsync(other.Id,business.Id,booking.Id,default) is not null||
           await store.SaveAsync(other.Id,business.Id,booking.Id,preference,default)!=BookingOutcome.NotFound||
           await store.SaveAsync(customer.Id,business.Id,booking.Id, preference with {Amount=31},default)!=BookingOutcome.Invalid||
           await store.SaveAsync(customer.Id,business.Id,booking.Id,preference,default)!=BookingOutcome.Saved||await store.GenerateAsync(default)!=0)
            throw new Exception("Reminder scoping, input range or not-yet-due guard failed.");
        clock.Now=due;
        var generated=await Task.WhenAll(Enumerable.Range(0,6).Select(async _=>{
            await using var separate=new OperationsDbContext(OperationsDbContext.Configure(new(),connection).Options);
            var separateScope=new TenantScope(separate);var separateLocks=new BookingEngine(separate,separateScope,clock);
            return await new AppointmentReminderStore(separate,separateLocks,separateScope,clock).GenerateAsync(default);
        }));
        var source=AppointmentReminderPolicy.SourceKey(booking.Id,date,start);
        var notice=await db.Notifications.AsNoTracking().SingleAsync(n=>n.SourceKey==source&&n.Kind=="appointment_due");
        if(generated.Sum()!=1||notice.RecipientAccountId!=customer.Id||notice.BusinessId!=business.Id)
            throw new Exception("Concurrent appointment notice duplicate or wrong recipient.");

        using var receiver=ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        var p=receiver.ExportParameters(false).Q;
        var pushDestination=new PushDestination("https://fcm.googleapis.com/fcm/send/synthetic-"+Guid.NewGuid().ToString("N"),
            WebPushEncoding.Encode([4,..p.X!,..p.Y!]),WebPushEncoding.Encode(RandomNumberGenerator.GetBytes(16)));
        var push=new AppointmentPushStore(db,engine,clock);
        if(await push.SubscribeAsync(customer.Id,pushDestination,default)!=BookingOutcome.Saved||
           await push.SubscribeAsync(other.Id,pushDestination,default)!=BookingOutcome.Conflict||
           await push.SubscribeAsync(customer.Id,pushDestination with {Endpoint="https://127.0.0.1/push"},default)!=BookingOutcome.Invalid)
            throw new Exception("Push subscription ownership or SSRF guard failed.");
        var candidate=(await push.CandidatesAsync(due.AddMinutes(-1),Guid.Empty,Guid.Empty,default)).Single(x=>x.NotificationId==notice.Id);
        var claim=await push.ClaimAsync(candidate,due.AddMinutes(-1),default)??throw new Exception("Missing first push claim.");
        if(await push.ClaimAsync(candidate,due.AddMinutes(-1),default)!=null)throw new Exception("Duplicate push claim.");
        await push.CompleteAsync(claim,"retry",default);
        if(await push.ClaimAsync(candidate,due.AddMinutes(-1),default)!=null)throw new Exception("Premature push retry.");
        clock.Now=due.AddMinutes(3);
        var retry=await push.ClaimAsync(candidate,due.AddMinutes(-1),default)??throw new Exception("Explicit-rate limit retry not made.");
        await push.CompleteAsync(retry,"gone",default);
        if(await push.ClaimAsync(candidate,due.AddMinutes(-1),default)!=null)throw new Exception("Revoked push endpoint was claimed again.");

        // Test a funded local fixture: claim must still use the existing wallet,
        // tariff, reservation and unique delivery path; no transport is called.
        var funding=new VerifiedWalletPayment {Id=Guid.NewGuid(),BusinessId=business.Id,Gateway="test-verified-gateway",Reference="reminder-test-"+Guid.NewGuid().ToString("N"),AmountRial=1000000,VerifiedUtc=clock.Now};
        db.Add(funding);await db.SaveChangesAsync();
        var wallet=new SmsWallet(db,scope,clock);
        if((await wallet.CreditVerifiedPaymentAsync(funding.Id,default)).Outcome!=WalletOutcome.Saved)throw new Exception("Test wallet funding failed.");
        var sms=new SmsOutbox(db,engine,new RecurringDueQueries(db,scope),wallet,clock);
        var smsClaim=await sms.ClaimAsync(notice.Id,due.AddMinutes(-1),default)??throw new Exception("Appointment SMS did not use existing wallet/outbox.");
        await sms.MarkUnknownAsync(smsClaim.Id,default);
        if(await sms.ClaimAsync(notice.Id,due.AddMinutes(-1),default)!=null)throw new Exception("Unknown SMS must not resend.");

        // A newly accepted moved booking gets a new source key; old notices are
        // historical and cannot be claimed even if the device registers later.
        await db.Bookings.Where(b=>b.Id==booking.Id).ExecuteUpdateAsync(set=>set.SetProperty(b=>b.Start,start.AddHours(1)).SetProperty(b=>b.End,start.AddHours(2)),default);
        if(await push.SubscribeAsync(customer.Id,pushDestination with {Endpoint=pushDestination.Endpoint+"-new"},default)!=BookingOutcome.Saved)throw new Exception("Second device failed.");
        var stale=(await push.CandidatesAsync(due.AddMinutes(-1),Guid.Empty,Guid.Empty,default)).Single(x=>x.NotificationId==notice.Id);
        if(await push.ClaimAsync(stale,due.AddMinutes(-1),default)!=null)throw new Exception("Stale rescheduled notice was claimed.");
        clock.Now=due.AddHours(1);
        await store.GenerateAsync(default);
        var moved=await db.Notifications.AsNoTracking().SingleAsync(n=>n.SourceKey==AppointmentReminderPolicy.SourceKey(booking.Id,date,start.AddHours(1)));
        await db.Bookings.Where(b=>b.Id==booking.Id).ExecuteUpdateAsync(set=>set.SetProperty(b=>b.Status,"cancelled"),default);
        var cancelled=(await push.CandidatesAsync(due.AddMinutes(-1),Guid.Empty,Guid.Empty,default)).Single(x=>x.NotificationId==moved.Id);
        if(await push.ClaimAsync(cancelled,due.AddMinutes(-1),default)!=null||
           await sms.ClaimAsync(moved.Id,due.AddMinutes(-1),default)!=null)throw new Exception("Cancelled appointment reminder was claimed.");
        Console.WriteLine("Appointment reminder UTC lead, tenant scope, concurrent notice deduplication, SMS wallet and stale-claim guard, Web Push subscription ownership, outbox retry and cancellation passed (no external transport).");
    }

    private static void CheckEncoding()
    {
        using var receiver=ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        var q=receiver.ExportParameters(false).Q;byte[] publicKey=[4,..q.X!,..q.Y!];var auth=RandomNumberGenerator.GetBytes(16);
        var destination=new PushDestination("https://fcm.googleapis.com/fcm/send/synthetic",WebPushEncoding.Encode(publicKey),WebPushEncoding.Encode(auth));
        var payload=Encoding.UTF8.GetBytes("""{"notification":{"title":"پرتایم"}}""");
        var wire=WebPushEncoding.Encrypt(destination,payload);
        var salt=wire[..16];var peerPublic=wire[21..86];
        using var peer=ECDiffieHellman.Create(new ECParameters{Curve=ECCurve.NamedCurves.nistP256,Q=new ECPoint{X=peerPublic[1..33],Y=peerPublic[33..65]}});
        var shared=receiver.DeriveRawSecretAgreement(peer.PublicKey);
        var ikm=HKDF.DeriveKey(HashAlgorithmName.SHA256,shared,32,auth,[..Encoding.ASCII.GetBytes("WebPush: info"),0,..publicKey,..peerPublic]);
        var key=HKDF.DeriveKey(HashAlgorithmName.SHA256,ikm,16,salt,Encoding.ASCII.GetBytes("Content-Encoding: aes128gcm\0"));
        var nonce=HKDF.DeriveKey(HashAlgorithmName.SHA256,ikm,12,salt,Encoding.ASCII.GetBytes("Content-Encoding: nonce\0"));
        var plaintext=new byte[wire.Length-86-16];using(var aes=new AesGcm(key,16))aes.Decrypt(nonce,wire[86..^16],wire[^16..],plaintext);
        if(!plaintext.SequenceEqual(payload.Append((byte)2)))throw new Exception("Web Push ciphertext could not be decrypted by receiver.");
        using var vapid=ECDsa.Create(ECCurve.NamedCurves.nistP256);var parameters=vapid.ExportParameters(true);
        var pub=WebPushEncoding.Encode([4,..parameters.Q.X!,..parameters.Q.Y!]);var priv=WebPushEncoding.Encode(parameters.D!);
        var header=WebPushEncoding.Vapid(destination.Endpoint,pub,priv,"mailto:operator@example.invalid",DateTimeOffset.UtcNow);
        var jwt=header[8..].Split(", k=")[0].Split('.');
        using var token=JsonDocument.Parse(WebPushEncoding.Decode(jwt[1]));
        if(token.RootElement.GetProperty("aud").GetString()!="https://fcm.googleapis.com"||
           !vapid.VerifyData(Encoding.ASCII.GetBytes(jwt[0]+"."+jwt[1]),WebPushEncoding.Decode(jwt[2]),HashAlgorithmName.SHA256,DSASignatureFormat.IeeeP1363FixedFieldConcatenation))
            throw new Exception("Invalid VAPID signature or audience.");
    }
}
