using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using PerTime.Identity;

#if LOCAL_ACCEPTANCE
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("PerTime.Authentication.Checks")]
#endif

internal static class WorkspaceIdentity
{
    internal static string Owner(ClaimsPrincipal user)=>user.FindFirstValue(ClaimTypes.NameIdentifier)??"";
    internal static bool IsLegacy(ClaimsPrincipal user)=>Owner(user)=="customer-demo";
    internal static string Mobile(ClaimsPrincipal user)=>user.FindFirstValue("pertime.local.mobile")??(IsLegacy(user)?"09120000000":"");
    internal static string? MaskedMobile(ClaimsPrincipal user)=>Mobile(user) is {Length:>=4} mobile ? "••••"+mobile[^4..] : null;
#if LOCAL_ACCEPTANCE
    internal static readonly string[] Roles=["customer","provider","admin"];
    internal const string SessionSelector="LocalPanelSession";
    internal static string Scheme(string role)=>"LocalPanelSession-"+role;
    internal static string CookieName(string role)=>"__Host-pertime-local-"+role;
    internal static string SelectScheme(HttpContext context)
    {
        if(context.Request.Headers.TryGetValue("X-PerTime-Panel",out var header))
            return header.Count==1 && header[0] is { } role && Roles.Contains(role) ? Scheme(role) : Scheme("invalid");
        // A same-origin image element has no custom panel header. Select only the
        // role encoded by a photo read route; the endpoint still enforces consent or ownership.
        if(context.Request.Path.Value is "/api/v1/realtime/customer" or "/api/v1/realtime/provider")
            return Scheme(context.Request.Path.Value.EndsWith("/customer",StringComparison.Ordinal)?"customer":"provider");
        if(HttpMethods.IsGet(context.Request.Method))
        {
            var parts=context.Request.Path.Value?.Split('/',StringSplitOptions.RemoveEmptyEntries);
            if(parts is ["api","v1","workspace","customer" or "provider","businesses",var id,"photo"] && int.TryParse(id,out _))
                return Scheme(parts[3]);
        }
        // Headerless integrations can use one session; multiple sessions are ambiguous.
        var present=Roles.Where(role=>context.Request.Cookies.ContainsKey(CookieName(role))).ToArray();
        return present.Length==1?Scheme(present[0]):Scheme("invalid");
    }
    private sealed record MobileInput(string? Mobile,string? Role);
    private sealed record VerifyInput(string? Mobile,Guid ChallengeId,string? Code,string? Role,string? DisplayName=null);
    private sealed record AdminInput(string? Username,string? Password);
    internal sealed record AccountRow(string Id,string Mobile,string DisplayName);

    internal sealed class Challenges(bool live,byte[]? signingKey=null)
    {
        private sealed record Entry(OtpChallenge Challenge,int Failed,bool Consumed,string Role);
        private readonly byte[] key=signingKey?.ToArray()??RandomNumberGenerator.GetBytes(32);
        private readonly Dictionary<string,Entry> entries=new();
        private readonly object gate=new();
        public (Guid Id,string Code)? Issue(string mobile,string role)
        {
            lock(gate)
            {
                var now=DateTimeOffset.UtcNow;
                foreach(var expired in entries.Where(x=>x.Value.Challenge.ExpiresAt<=now).Select(x=>x.Key).ToArray()) entries.Remove(expired);
                var destination=live?mobile:mobile+":"+role;
                entries.TryGetValue(destination,out var prior);
                if(live&&prior is not null&&(prior.Challenge.NextSendAt>now||(!prior.Consumed&&prior.Failed>=5)))return null;
                if(!entries.ContainsKey(destination)&&entries.Count>=1000)return null;
                var challenge=OtpChallenge.Issue(now,key,out var code);
                entries[destination]=new(challenge,live&&prior is {Consumed:false}?prior.Failed:0,false,role);
                return(challenge.Id,code);
            }
        }
        public void Invalidate(string mobile,string role,Guid id)
        {
            lock(gate)
            {
                var destination=live?mobile:mobile+":"+role;
                if(entries.TryGetValue(destination,out var entry)&&entry.Role==role&&entry.Challenge.Id==id)
                    entries[destination]=entry with {Consumed=true};
            }
        }
        public bool Consume(string mobile,string role,Guid id,string? code)
        {
            lock(gate)
            {
                var destination=live?mobile:mobile+":"+role;
                if(!entries.TryGetValue(destination,out var pending)||pending.Role!=role||pending.Challenge.Id!=id||pending.Consumed||pending.Failed>=5||pending.Challenge.ExpiresAt<=DateTimeOffset.UtcNow)return false;
                var valid=pending.Challenge.TryConsume(code,DateTimeOffset.UtcNow,key);
                entries[destination]=pending with {Consumed=valid,Failed=valid?pending.Failed:pending.Failed+1};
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
            new Claim(ClaimTypes.Name,account.DisplayName),new Claim("pertime.local.mobile","0"+account.Mobile[3..])],Scheme(role));
        await context.SignInAsync(Scheme(role),new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent=true, ExpiresUtc=DateTimeOffset.UtcNow.AddHours(24) });
        return Results.Ok(new{accountId=account.Id,role,displayName=account.DisplayName,maskedMobile="••••"+account.Mobile[^4..]});
    }
    public static void Map(WebApplication app)
    {
        var group=app.MapGroup("/api/v1/identity");
        var live=app.Configuration.GetValue<bool>("Kavenegar:OtpEnabled");
        var fixture=app.Configuration.GetValue<bool>("LocalAcceptance:TestOtpEnabled");
        var central=app.Services.GetService<PerTime.Api.WorkspaceCentralSso>();
        group.MapGet("/access-mode",()=>central is null
            ? Results.Ok(new{testAuthentication=fixture,adminPasswordEnabled=true,independentSessions=true})
            : Results.Ok(new{testAuthentication=false,adminPasswordEnabled=false,independentSessions=true,centralSso=true}));
        if(central is not null) central.Map(group);
        if(central is null)
        {
        var requestRoute=group.MapPost("/otp/request",async Task<IResult> (MobileInput input,Challenges challenges,HttpContext context,CancellationToken ct)=>{
            if(!IranianMobileNumber.TryParse(input.Mobile,out var mobile)||input.Role is not ("customer" or "provider"))return Results.BadRequest();
            if(!PerTime.Api.AccountAuthentication.MatchesPanel(context,input.Role))return Results.StatusCode(403);
            if(!live&&!fixture)return Results.StatusCode(503);
            var issued=challenges.Issue(mobile.CanonicalValue,input.Role);
            if(issued is null)return Results.StatusCode(live?429:503);
            if(fixture)return Results.Ok(new{challengeId=issued.Value.Id,resendSeconds=0,expiresSeconds=300,testCode=issued.Value.Code});
            try{await context.RequestServices.GetRequiredService<IOtpDelivery>().SendAsync(mobile,issued.Value.Code,ct);}
            catch(PerTime.Identity.SmsTransportException){challenges.Invalidate(mobile.CanonicalValue,input.Role,issued.Value.Id);return Results.StatusCode(503);}
            catch{challenges.Invalidate(mobile.CanonicalValue,input.Role,issued.Value.Id);throw;}
            return Results.Ok(new{challengeId=issued.Value.Id,resendSeconds=60,expiresSeconds=300});
        });
        if(live)requestRoute.RequireRateLimiting("local-otp-request");
        async Task<IResult> Verify(VerifyInput input,Challenges challenges,WorkspaceDb db,HttpContext context,CancellationToken ct)
        {
            if(!IranianMobileNumber.TryParse(input.Mobile,out var mobile)||input.Role is not ("customer" or "provider"))return Results.BadRequest();
            if(!PerTime.Api.AccountAuthentication.MatchesPanel(context,input.Role))return Results.StatusCode(403);
            if(!live&&!fixture)return Results.StatusCode(503);
            var name=input.DisplayName?.Trim();
            if(name is {Length:>120} || name?.Any(char.IsControl)==true)return Results.BadRequest();
            if(!challenges.Consume(mobile.CanonicalValue,input.Role,input.ChallengeId,input.Code))return Results.Unauthorized();
            var account=await Account(db,mobile.CanonicalValue,string.IsNullOrWhiteSpace(name)?"کاربر پرتایم":name,ct);
            if(input.Role=="provider")
                await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO LocalVerifiedProviders(AccountId) VALUES({account.Id}) ON CONFLICT(AccountId) DO NOTHING",ct);
            return await SignIn(context,account,input.Role!);
        }
        var verifyRoute=group.MapPost("/otp/verify",Verify);
        if(live)verifyRoute.RequireRateLimiting("local-otp-verify");
        // SQLite retains the verified automatic account registration workflow.
        foreach(var role in new[]{"customer","provider"})
        {
            var register=group.MapPost("/"+role+"/register",async Task<IResult> (VerifyInput input,Challenges challenges,WorkspaceDb db,HttpContext context,CancellationToken ct)=>
                input.Role!=role?Results.BadRequest():await Verify(input,challenges,db,context,ct));
            if(live)register.RequireRateLimiting("local-otp-verify");
        }
        var verifier=PerTime.Api.SandboxAuthentication.CreateLocalAcceptanceAdministrator();
        group.MapPost("/admin/login",async Task<IResult> (AdminInput input,WorkspaceDb db,HttpContext context,CancellationToken ct)=>{
            if(!PerTime.Api.AccountAuthentication.MatchesPanel(context,"admin"))return Results.StatusCode(403);
            if(!verifier.ValidateCredentials(input.Username,input.Password))return Results.Unauthorized();
            var account=await db.Database.SqlQuery<AccountRow>($"SELECT Id,Mobile,DisplayName FROM LocalAcceptanceAccounts WHERE Mobile={"+989000009999"}").SingleOrDefaultAsync(ct);
            return account is null?Results.Unauthorized():await SignIn(context,account,"admin");
        });
        }
        group.MapGet("/me",(ClaimsPrincipal user)=>Results.Ok(new {accountId=Owner(user),role=user.FindFirstValue(ClaimTypes.Role),displayName=user.FindFirstValue(ClaimTypes.Name),maskedMobile=MaskedMobile(user)})).RequireAuthorization();
        group.MapPost("/logout",async(HttpContext ctx)=>{
            central?.Remove(ctx.User);
            var role=ctx.User.FindFirstValue(ClaimTypes.Role);
            if(role is "customer" or "provider")
                ctx.RequestServices.GetRequiredService<PerTime.Api.BookingRealtimeBus>().CloseLocal(ctx.Request.Cookies[CookieName(role)]);
            await ctx.SignOutAsync(SessionSelector);return Results.NoContent();
        }).RequireAuthorization();
    }
    public static async Task InitializeAsync(WorkspaceDb db)
    {
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS LocalAcceptanceAccounts(Id TEXT PRIMARY KEY, Mobile TEXT NOT NULL UNIQUE, DisplayName TEXT NOT NULL)");
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS LocalVerifiedProviders(AccountId TEXT PRIMARY KEY REFERENCES LocalAcceptanceAccounts(Id))");
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS LocalAcceptanceSeed(Id INTEGER PRIMARY KEY CHECK(Id=1))");
        await using var tx=await db.Database.BeginTransactionAsync();
        string[] names=["علی رضایی","سارا محمدی","آرش احمدی","نگار کریمی"];
        (string First,string Last)[] owners=[("حمید","احمدی"),("رضا","مرادی"),("مهدی","حسینی"),("مریم","کاظمی"),("نرگس","صادقی"),("امیر","جمالی")];
        var businesses=new (string Name,string Category,string First,string Second,int Interval)[]
        {
            ("تعمیرگاه خودرو آفتاب","تعمیرگاه خودرو","بازدید دوره‌ای خودرو","بازدید ترمز",90),
            ("مرکز سرویس راه روشن","تعویض روغن و سرویس خودرو","تعویض روغن موتور","تعویض فیلتر هوا",90),
            ("آرایشگاه سرو","آرایشگاه","اصلاح مو","اصلاح صورت",30),
            ("سالن زیبایی مهتاب","خدمات زیبایی","خدمات مو","مراقبت پوست",30),
            ("مرکز دندانپزشکی بهار","دندانپزشکی","معاینه","جرم‌گیری",180),
            ("مرکز فیزیوتراپی سپید","فیزیوتراپی","ویزیت","جلسه فیزیوتراپی",14),
        };
        if(await db.Database.SqlQueryRaw<int>("SELECT Id AS Value FROM LocalAcceptanceSeed WHERE Id=1").AnyAsync())
        {
            for(int i=1;i<=4;i++)
            {
                var oldName=$"مشتری نمونه {i}";
                var mobile=$"+98900000100{i}";
                var national=$"0900000100{i}";
                var name=names[i-1];
                await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE LocalAcceptanceAccounts SET DisplayName={name} WHERE Mobile={mobile} AND DisplayName={oldName}");
                await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE DemoClients SET Name={name} WHERE Name={oldName} AND Id IN (SELECT ClientId FROM DemoClientMobiles WHERE Mobile={national})");
            }
            for(int i=0;i<businesses.Length;i++)
            {
                var oldName="مدیر "+businesses[i].Name;
                var mobile=$"+98900000200{i+1}";
                var owner=owners[i];
                var name=owner.First+" "+owner.Last;
                await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE LocalAcceptanceAccounts SET DisplayName={name} WHERE Mobile={mobile} AND DisplayName={oldName}");
                await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE DemoBusinessProfiles SET FirstName={owner.First},LastName={owner.Last} WHERE FirstName='مدیر' AND LastName='نمونه' AND BusinessId IN (SELECT b.Id FROM DemoBusinesses b JOIN LocalAcceptanceAccounts a ON a.Id=b.Owner WHERE a.Mobile={mobile} AND b.Name={businesses[i].Name})");
            }
            await tx.CommitAsync();return;
        }
        var accounts=new List<AccountRow>();
        for(int i=1;i<=4;i++)accounts.Add(await Account(db,$"+98900000100{i}",names[i-1],default));
        await Account(db,"+989000009999","مدیر پرتایم",default);
        var today=DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3.5));
        string Iso(DateOnly d)=>d.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);
        async Task<int> Last()=>await db.Database.SqlQueryRaw<int>("SELECT last_insert_rowid() AS Value").SingleAsync();
        for(int i=0;i<businesses.Length;i++)
        {
            var b=businesses[i];
            var owner=owners[i];
            var provider=await Account(db,$"+98900000200{i+1}",owner.First+" "+owner.Last,default);
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoCategories(Name) VALUES({b.Category}) ON CONFLICT(Name) DO NOTHING");
            int cat=await db.Database.SqlQuery<int>($"SELECT Id AS Value FROM DemoCategories WHERE Name={b.Category}").SingleAsync();
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoBusinesses(Owner,Name) VALUES({provider.Id},{b.Name})");int bid=await Last();
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoBusinessProfiles(BusinessId,FirstName,LastName,Province,City,Address,CategoryId) VALUES({bid},{owner.First},{owner.Last},{"تهران"},{"تهران"},{"نشانی آزمایشی"},{cat})");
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
