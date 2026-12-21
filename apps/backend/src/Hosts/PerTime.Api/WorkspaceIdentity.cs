using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using PerTime.Identity;

internal static class WorkspaceIdentity
{
    internal static string Owner(ClaimsPrincipal user)=>user.FindFirstValue(ClaimTypes.NameIdentifier)??"";
    internal static bool IsLegacy(ClaimsPrincipal user)=>Owner(user)=="customer-demo";
    internal static string Mobile(ClaimsPrincipal user)=>user.FindFirstValue("pertime.local.mobile")??(IsLegacy(user)?"09120000000":"");
    internal static string? MaskedMobile(ClaimsPrincipal user)=>Mobile(user) is {Length:>=4} mobile ? "••••"+mobile[^4..] : null;
#if LOCAL_ACCEPTANCE
    private sealed record MobileInput(string? Mobile);
    private sealed record VerifyInput(string? Mobile,Guid ChallengeId,string? Code,string? Role);
    private sealed record AdminInput(string? Username,string? Password);
    internal sealed record AccountRow(string Id,string Mobile,string DisplayName);

    internal sealed class Challenges
    {
        private sealed record Entry(OtpChallenge Challenge,int Failed,bool Consumed);
        private readonly byte[] key=RandomNumberGenerator.GetBytes(32);
        private readonly Dictionary<string,Entry> entries=new();
        private readonly object gate=new();
        public (Guid Id,string Code)? Issue(string mobile)
        {
            lock(gate)
            {
                var now=DateTimeOffset.UtcNow;
                foreach(var expired in entries.Where(x=>x.Value.Challenge.ExpiresAt<=now).Select(x=>x.Key).ToArray()) entries.Remove(expired);
                entries.TryGetValue(mobile,out var previous);
                if(previous is not null&&(previous.Challenge.NextSendAt>now || previous.Failed>=5&&!previous.Consumed)) return null;
                if(previous is null&&entries.Count>=1000)return null;
                var challenge=OtpChallenge.Issue(now,key,out var code);
                entries[mobile]=new(challenge,previous?.Consumed==false?previous.Failed:0,false);
                return(challenge.Id,code);
            }
        }
        public bool Consume(string mobile,Guid id,string? code)
        {
            lock(gate)
            {
                if(!entries.TryGetValue(mobile,out var pending)||pending.Challenge.Id!=id||pending.Consumed||pending.Failed>=5||pending.Challenge.ExpiresAt<=DateTimeOffset.UtcNow)return false;
                var valid=pending.Challenge.TryConsume(code,DateTimeOffset.UtcNow,key);
                entries[mobile]=pending with {Consumed=valid,Failed=valid?pending.Failed:pending.Failed+1};
                return valid;
            }
        }
    }

    private static async Task<AccountRow> Account(WorkspaceDb db,string canonical,string name,CancellationToken ct)
    {
        var id=Guid.NewGuid().ToString();
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO LocalAcceptanceAccounts(Id,Mobile,DisplayName) VALUES({id},{canonical},{name}) ON CONFLICT(Mobile) DO NOTHING",ct);
        return await db.Database.SqlQuery<AccountRow>($"SELECT Id,Mobile,DisplayName FROM LocalAcceptanceAccounts WHERE Mobile={canonical}").SingleAsync(ct);
    }
    private static async Task<IResult> SignIn(HttpContext context,AccountRow account,string role)
    {
        var identity=new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier,account.Id),new Claim(ClaimTypes.Role,role),
            new Claim(ClaimTypes.Name,account.DisplayName),new Claim("pertime.local.mobile","0"+account.Mobile[3..])],CookieAuthenticationDefaults.AuthenticationScheme);
        await context.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent=false, ExpiresUtc=DateTimeOffset.UtcNow.AddHours(24) });
        return Results.Ok(new{accountId=account.Id,role,displayName=account.DisplayName,maskedMobile="••••"+account.Mobile[^4..]});
    }
    public static void Map(WebApplication app)
    {
        var group=app.MapGroup("/api/v1/identity");
        group.MapGet("/access-mode",()=>Results.Ok(new{testAuthentication=true,adminPasswordEnabled=true}));
        group.MapPost("/otp/request",(MobileInput input,Challenges challenges)=>{
            if(!IranianMobileNumber.TryParse(input.Mobile,out var mobile))return Results.BadRequest();
            var issued=challenges.Issue(mobile.CanonicalValue);
            return issued is null?Results.StatusCode(429):Results.Ok(new{challengeId=issued.Value.Id,resendSeconds=60,expiresSeconds=300,testCode=issued.Value.Code});
        }).RequireRateLimiting("local-otp-request");
        group.MapPost("/otp/verify",async Task<IResult> (VerifyInput input,Challenges challenges,WorkspaceDb db,HttpContext context,CancellationToken ct)=>{
            if(!IranianMobileNumber.TryParse(input.Mobile,out var mobile)||input.Role is not ("customer" or "provider"))return Results.BadRequest();
            if(!challenges.Consume(mobile.CanonicalValue,input.ChallengeId,input.Code))return Results.Unauthorized();
            var account=await Account(db,mobile.CanonicalValue,"کاربر پرتایم",ct);
            return await SignIn(context,account,input.Role!);
        }).RequireRateLimiting("local-otp-verify");
        var verifier=PerTime.Api.SandboxAuthentication.CreateLocalAcceptanceAdministrator();
        group.MapPost("/admin/login",async Task<IResult> (AdminInput input,WorkspaceDb db,HttpContext context,CancellationToken ct)=>{
            if(!verifier.ValidateCredentials(input.Username,input.Password))return Results.Unauthorized();
            var account=await db.Database.SqlQuery<AccountRow>($"SELECT Id,Mobile,DisplayName FROM LocalAcceptanceAccounts WHERE Mobile={"+989000009999"}").SingleOrDefaultAsync(ct);
            return account is null?Results.Unauthorized():await SignIn(context,account,"admin");
        }).RequireRateLimiting("local-admin-login");
        group.MapGet("/me",(ClaimsPrincipal user)=>Results.Ok(new {accountId=Owner(user),role=user.FindFirstValue(ClaimTypes.Role),displayName=user.FindFirstValue(ClaimTypes.Name),maskedMobile=MaskedMobile(user)})).RequireAuthorization();
        group.MapPost("/logout",async(HttpContext ctx)=>{await ctx.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);return Results.NoContent();}).RequireAuthorization();
    }
    public static async Task InitializeAsync(WorkspaceDb db)
    {
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS LocalAcceptanceAccounts(Id TEXT PRIMARY KEY, Mobile TEXT NOT NULL UNIQUE, DisplayName TEXT NOT NULL)");
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS LocalAcceptanceSeed(Id INTEGER PRIMARY KEY CHECK(Id=1))");
        await using var tx=await db.Database.BeginTransactionAsync();
        if(await db.Database.SqlQueryRaw<int>("SELECT Id AS Value FROM LocalAcceptanceSeed WHERE Id=1").AnyAsync()){await tx.CommitAsync();return;}
        var accounts=new List<AccountRow>();
        for(int i=1;i<=4;i++)accounts.Add(await Account(db,$"+98900000100{i}",$"مشتری نمونه {i}",default));
        await Account(db,"+989000009999","مدیر پرتایم",default);
        var businesses=new (string Name,string Category,string First,string Second,int Interval)[]
        {
            ("تعمیرگاه خودرو آفتاب","تعمیرگاه خودرو","بازدید دوره‌ای خودرو","بازدید ترمز",90),
            ("مرکز سرویس راه روشن","تعویض روغن و سرویس خودرو","تعویض روغن موتور","تعویض فیلتر هوا",90),
            ("آرایشگاه سرو","آرایشگاه","اصلاح مو","اصلاح صورت",30),
            ("سالن زیبایی مهتاب","خدمات زیبایی","خدمات مو","مراقبت پوست",30),
            ("مرکز دندانپزشکی بهار","دندانپزشکی","معاینه","جرم‌گیری",180),
            ("مرکز فیزیوتراپی سپید","فیزیوتراپی","ویزیت","جلسه فیزیوتراپی",14),
        };
        var today=DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3.5));
        string Iso(DateOnly d)=>d.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);
        async Task<int> Last()=>await db.Database.SqlQueryRaw<int>("SELECT last_insert_rowid() AS Value").SingleAsync();
        for(int i=0;i<businesses.Length;i++)
        {
            var b=businesses[i];
            var provider=await Account(db,$"+98900000200{i+1}","مدیر "+b.Name,default);
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoCategories(Name) VALUES({b.Category}) ON CONFLICT(Name) DO NOTHING");
            int cat=await db.Database.SqlQuery<int>($"SELECT Id AS Value FROM DemoCategories WHERE Name={b.Category}").SingleAsync();
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoBusinesses(Owner,Name) VALUES({provider.Id},{b.Name})");int bid=await Last();
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoBusinessProfiles(BusinessId,FirstName,LastName,Province,City,Address,CategoryId) VALUES({bid},{"مدیر"},{"نمونه"},{"تهران"},{"تهران"},{"نشانی آزمایشی"},{cat})");
            if(i<2)await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoFieldDefinitions(CategoryId,Label,Type,Required,OptionsJson) VALUES({cat},{"کارکرد خودرو"},{"number"},0,{"[]"}) ON CONFLICT(CategoryId,Label) DO NOTHING");
            var services=new List<(int Id,string Name,int Days)>();
            foreach(var service in new[]{b.First,b.Second})
            {
                await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoServices(BusinessId,CategoryId,Name,IntervalDays) VALUES({bid},{cat},{service},{b.Interval})");
                services.Add((await Last(),service,b.Interval));
            }
            var weekly=new WorkspaceSchedules.Schedule(Enumerable.Range(0,7).Select(day=>new WorkspaceSchedules.Day(day!=6,"09:00","13:00",true,"15:00","19:00")).ToArray(),[]);
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoWorkSchedules(BusinessId,ScheduleJson) VALUES({bid},{JsonSerializer.Serialize(weekly)})");
            for(int j=0;j<2;j++)
            {
                var customer=accounts[j==0?0:1+i%3];
                await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoClients(BusinessId,Name) VALUES({bid},{customer.DisplayName})");int cid=await Last();
                await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoClientMobiles(ClientId,BusinessId,Mobile) VALUES({cid},{bid},{"0"+customer.Mobile[3..]})");
                await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO LocalGrantedClients(ClientId) VALUES({cid})");
                foreach(var service in services)
                {
                    var visited=j==0?today.AddDays(-service.Days+i+1):today.AddDays(-1-i%6);
                    var due=visited.AddDays(service.Days);
                    await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoClientVisits(BusinessId,ClientId,ServiceId,CategoryId,Service,Date,BaseDue,NextDate,Note) VALUES({bid},{cid},{service.Id},{cat},{service.Name},{Iso(visited)},{Iso(due)},{Iso(due)},{""})");
                    if(i<2)
                    {
                        var visitId=await Last();
                        var fieldId=await db.Database.SqlQuery<int>($"SELECT Id AS Value FROM DemoFieldDefinitions WHERE CategoryId={cat} AND Label={"کارکرد خودرو"}").SingleAsync();
                        var snapshot=JsonSerializer.Serialize(new[]{new WorkspaceCatalog.FieldSnapshot(fieldId,"کارکرد خودرو","number",false,[],"45000")});
                        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoVisitFields(VisitId,SnapshotJson) VALUES({visitId},{snapshot})");
                    }
                }
                var booked=j==0?today.AddDays(i+1):today.AddDays(-i-1);
                if(booked.DayOfWeek==DayOfWeek.Friday)booked=booked.AddDays(j==0?1:-1);
                await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoBookings(BusinessId,ServiceId,ClientId,CustomerId,Date,Start,End,Status) VALUES({bid},{services[0].Id},{cid},{customer.Id},{Iso(booked)},{"10:00"},{"10:30"},{(j==0?"pending":"accepted")})");
            }
        }
        await db.Database.ExecuteSqlRawAsync("INSERT INTO LocalAcceptanceSeed(Id) VALUES(1)");
        await tx.CommitAsync();
    }
#endif
}
