#if LOCAL_ACCEPTANCE
using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PerTime.Identity;
using PerTime.Operations;

// Additional fictional accounts for the isolated machine-local acceptance database.
// This class is compiled only in Debug, never in the release image.
internal static class WorkspaceExpandedFixtures
{
    private sealed record Person(string First,string Last) { public string Name=>First+" "+Last; }
    private sealed record Shop(Person Owner,string Name,string Category,string Province,string City,string Service1,int Days1,string Service2,int Days2);
    private sealed record Customer(string Id,string Mobile,string Name);

    private static readonly Person[] Customers=
    [
        new("آرمان","نوری"),new("ریحانه","موسوی"),new("سامان","قاسمی"),new("مهسا","شریفی"),
        new("کیان","رحیمی"),new("آوا","اکبری"),new("پیمان","یزدانی"),new("الهام","نیک‌خواه"),
        new("نیما","فراهانی"),new("پرستو","سلطانی"),new("سحر","حیدری"),new("میلاد","اسدی")
    ];

    private static readonly Shop[] Shops=
    [
        new(new("فرهاد","باقری"),"تعمیرگاه خودرو پویش","تعمیرگاه خودرو","تهران","تهران","بازدید دوره‌ای موتور",90,"تنظیم فرمان",180),
        new(new("وحید","نصیری"),"مرکز سرویس خودرو تکین","تعویض روغن و سرویس خودرو","البرز","کرج","تعویض روغن و فیلتر",90,"بازدید فیلتر هوا",90),
        new(new("سعید","رضوانی"),"آرایشگاه مردانه باران","آرایشگاه","تهران","تهران","اصلاح مو",30,"اصلاح ریش",14),
        new(new("سمیرا","بهرامی"),"سالن زیبایی ارغوان","خدمات زیبایی","فارس","شیراز","مراقبت مو",30,"پاکسازی پوست صورت",45),
        new(new("آیدا","جعفری"),"مرکز دندانپزشکی سپیدار","دندانپزشکی","اصفهان","اصفهان","معاینه دوره‌ای",180,"جرم‌گیری",180),
        new(new("کاوه","کمالی"),"مرکز فیزیوتراپی الوند","فیزیوتراپی","همدان","همدان","جلسه فیزیوتراپی",14,"تمرین درمانی",14),
        new(new("امین","مهدوی"),"سرویس لوازم خانگی کاج","تعمیر لوازم خانگی","خراسان رضوی","مشهد","بازدید ماشین لباسشویی",180,"سرویس یخچال",180),
        new(new("محسن","پارسا"),"قالیشویی نقش و نگار","قالیشویی","آذربایجان شرقی","تبریز","شست‌وشوی فرش ماشینی",180,"شست‌وشوی مبلمان",180),
        new(new("نازنین","عابدی"),"خدمات رایانه آبان","خدمات رایانه","گیلان","رشت","سرویس و گردگیری لپ‌تاپ",180,"بررسی سلامت رایانه",90),
        new(new("بهنام","متین"),"تعمیرگاه خودرو راه نو","تعمیرگاه خودرو","فارس","شیراز","بازدید ترمز",90,"تعمیر و تنظیم فرمان",180),
        new(new("شهاب","سلیمانی"),"مرکز روغن و فیلتر تابان","تعویض روغن و سرویس خودرو","اصفهان","اصفهان","تعویض فیلتر روغن",90,"تنظیم باد لاستیک",30),
        new(new("زهرا","نادری"),"سالن زیبایی نیلوفر","خدمات زیبایی","خراسان رضوی","مشهد","کوتاهی مو",45,"مراقبت پوست",30),
        new(new("آرزو","محمودی"),"مرکز دندانپزشکی نیایش","دندانپزشکی","البرز","کرج","معاینه",180,"کنترل سلامت لثه",180),
        new(new("آرش","شمس"),"آرایشگاه ناردون","آرایشگاه","گیلان","رشت","اصلاح ساده",30,"اصلاح صورت",14)
    ];

    internal static async Task ImportAsync(WorkspaceDb db)
    {
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS LocalExpandedFixtureImports (Id INTEGER PRIMARY KEY CHECK(Id=1))");
        await using var tx=await db.Database.BeginTransactionAsync();
        if(await db.Database.SqlQueryRaw<int>("SELECT Id AS Value FROM LocalExpandedFixtureImports WHERE Id=1").AnyAsync())
        {
            await tx.CommitAsync();
            return;
        }

        // Treat these formatted numbers as unassigned fictional test identifiers, not real
        // contact data. If a number already exists (including a pending private invite), do
        // not repurpose the existing account, relationship or its saved name.
        var customers=new Customer?[Customers.Length];
        for(int i=0;i<customers.Length;i++)
            customers[i]=await AddFreshAccount(db,Customers[i],National(4,i+1));

        var today=DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3.5));
        var now=DateTime.UtcNow.ToString("O",CultureInfo.InvariantCulture);
        var addedShops=0;
        var addedCustomers=customers.Count(c=>c is not null);
        for(int i=0;i<Shops.Length;i++)
        {
            var shop=Shops[i];
            var owner=await AddFreshAccount(db,shop.Owner,National(5,i+1));
            if(owner is null)continue;
            addedShops++;
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO LocalVerifiedProviders(AccountId) VALUES({owner.Id})");
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoCategories(Name) VALUES({shop.Category}) ON CONFLICT(Name) DO NOTHING");
            int cat=await db.Database.SqlQuery<int>($"SELECT Id AS Value FROM DemoCategories WHERE Name={shop.Category}").SingleAsync();
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoBusinesses(Owner,Name) VALUES({owner.Id},{shop.Name})");
            int bid=await Last(db);
            // Real province/city labels, a clearly fictional street description; no copied addresses.
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoBusinessProfiles(BusinessId,FirstName,LastName,Province,City,Address,CategoryId) VALUES({bid},{shop.Owner.First},{shop.Owner.Last},{shop.Province},{shop.City},{"نشانی آزمایشی، مراجعه حضوری ندارد"},{cat})");

            var services=new List<(int Id,string Name,int Days)>();
            foreach(var service in new[]{(Name:shop.Service1,Days:shop.Days1),(Name:shop.Service2,Days:shop.Days2)})
            {
                if(service.Days is <1 or >3650)throw new InvalidOperationException("Invalid local fixture service interval.");
                await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoServices(BusinessId,CategoryId,Name,IntervalDays) VALUES({bid},{cat},{service.Name},{service.Days})");
                services.Add((await Last(db),service.Name,service.Days));
            }

            var duration=new[]{30,45,60}[i%3];
            var start=i%2==0?"09:00":"10:00";
            var schedule=new WorkspaceSchedules.Schedule(Enumerable.Range(0,7)
                .Select(day=>new WorkspaceSchedules.Day(day!=6||i%4==2,start,"13:00",true,"15:00","19:00")).ToArray(),[],duration);
            if(!WorkspaceSchedules.Valid(schedule))throw new InvalidOperationException("Invalid local fixture schedule.");
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoWorkSchedules(BusinessId,ScheduleJson) VALUES({bid},{JsonSerializer.Serialize(schedule)})");

            var memberIndices=new[]{(i*2)%customers.Length,(i*2+1)%customers.Length,(i*2+5)%customers.Length};
            for(int j=0;j<memberIndices.Length;j++)
            {
                if(customers[memberIndices[j]] is not { } customer)continue;
                await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoClients(BusinessId,Name) VALUES({bid},{customer.Name})");
                int cid=await Last(db);
                await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoClientMobiles(ClientId,BusinessId,Mobile) VALUES({cid},{bid},{customer.Mobile})");
                await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO LocalGrantedClients(ClientId) VALUES({cid})");
                // These are pre-approved synthetic relationships, never grants of access
                // to real customer records. Equal timestamps preserve seed-notice behavior.
                await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO LocalBusinessRelationships(BusinessId,Mobile,State,ClientId,RequestedUtc,DecidedUtc) VALUES({bid},{customer.Mobile},'granted',{cid},{now},{now})");

                for(int s=0;s<services.Count;s++)
                {
                    var service=services[s];
                    var fields=await VisitFields(db,cat,i,j);
                    // The owner may have changed an existing category's required fields.
                    // Never invent values for an unknown required field or bypass validation.
                    if(fields is null)continue;
                    var visited=s==0?today.AddDays(-service.Days+i%7+1):today.AddDays(-2-i%7);
                    if(visited>today)throw new InvalidOperationException("Invalid local fixture visit date.");
                    var due=visited.AddDays(service.Days);
                    await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoClientVisits(BusinessId,ClientId,ServiceId,CategoryId,Service,Date,BaseDue,NextDate,Note) VALUES({bid},{cid},{service.Id},{cat},{service.Name},{Iso(visited)},{Iso(due)},{Iso(due)},{""})");
                    int visitId=await Last(db);
                    await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoVisitFields(VisitId,SnapshotJson) VALUES({visitId},{JsonSerializer.Serialize(fields)})");
                }

                // Separate dates for each business prevent cross-business conflicts even
                // when the same synthetic customer has several memberships.
                var date=today.AddDays(j==2?-(i*3+1):i*3+1);
                var from=TimeOnly.ParseExact(start,"HH:mm",CultureInfo.InvariantCulture).AddMinutes(j*duration);
                var until=from.AddMinutes(duration);
                while(!schedule.Days[((int)date.DayOfWeek+1)%7].Enabled)date=date.AddDays(j==2?-1:1);
                var startText=Time(from);var endText=Time(until);
                if(!WorkspaceSchedules.Available(schedule,date,startText,endText)||
                   !BookingAvailability.IsSlot(TimeOnly.ParseExact(start,"HH:mm",CultureInfo.InvariantCulture),new TimeOnly(13,0),from,until,duration))
                    throw new InvalidOperationException("Invalid local fixture appointment slot.");
                var day=Iso(date);
                if(await db.Database.SqlQuery<int>($"SELECT Id AS Value FROM DemoBookings WHERE Date={day} AND Status IN ('pending','accepted') AND (BusinessId={bid} OR CustomerId={customer.Id}) AND Start<{endText} AND End>{startText}").AnyAsync())
                    continue;
                var status=j==0?"pending":"accepted";
                await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoBookings(BusinessId,ServiceId,ClientId,CustomerId,Date,Start,End,Status) VALUES({bid},{services[0].Id},{cid},{customer.Id},{day},{startText},{endText},{status})");
            }

            if(customers[(i*2+8)%customers.Length] is { } pending)
            {
                await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO LocalBusinessRelationships(BusinessId,Mobile,State,RequestedUtc) VALUES({bid},{pending.Mobile},'pending',{now})");
                await WorkspaceNotifications.RecordMembershipInvite(db,bid,pending.Mobile,default);
            }
        }
        await db.Database.ExecuteSqlRawAsync("INSERT INTO LocalExpandedFixtureImports(Id) VALUES(1)");
        await tx.CommitAsync();
        Console.WriteLine($"Expanded synthetic local catalog imported ({addedShops} businesses, {addedCustomers} customers).");
    }

    private static string National(int group,int index)=>$"0900000{group}{index:000}";
    private static string Iso(DateOnly d)=>d.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
    private static string Time(TimeOnly time)=>time.ToString("HH:mm",CultureInfo.InvariantCulture);
    private static Task<int> Last(WorkspaceDb db)=>db.Database.SqlQueryRaw<int>("SELECT last_insert_rowid() AS Value").SingleAsync();

    private static async Task<Customer?> AddFreshAccount(WorkspaceDb db,Person person,string national)
    {
        if(!IranianMobileNumber.TryParse(national,out var number)||"0"+number.CanonicalValue[3..]!=national)
            throw new InvalidOperationException("Invalid local fixture mobile.");
        var mobile=number.CanonicalValue;
        if(await db.Database.SqlQuery<int>($"SELECT 1 AS Value WHERE EXISTS(SELECT 1 FROM LocalAcceptanceAccounts WHERE Mobile={mobile}) OR EXISTS(SELECT 1 FROM LocalBusinessRelationships WHERE Mobile={national}) OR EXISTS(SELECT 1 FROM DemoClientMobiles WHERE Mobile={national})").AnyAsync())
            return null;
        var id=Guid.NewGuid().ToString();
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO LocalAcceptanceAccounts(Id,Mobile,DisplayName) VALUES({id},{mobile},{person.Name})");
        return new Customer(id,national,person.Name);
    }

    private static async Task<WorkspaceCatalog.FieldSnapshot[]?> VisitFields(WorkspaceDb db,int cat,int i,int j)
    {
        var fields=await db.Database.SqlQuery<WorkspaceCatalog.FieldRow>($"SELECT Id,CategoryId,Label,Type,Required,OptionsJson FROM DemoFieldDefinitions WHERE CategoryId={cat} ORDER BY Id").ToListAsync();
        var snapshots=new List<WorkspaceCatalog.FieldSnapshot>();
        foreach(var field in fields)
        {
            var options=JsonSerializer.Deserialize<string[]>(field.OptionsJson)??[];
            var definition=new WorkspaceCatalog.FieldDefinition(field.Id,field.CategoryId,field.Label,field.Type,field.Required,options);
            var value=field.Label switch
            {
                "مدل خودرو"=>new[]{"پژو ۲۰۶","سمند LX","دنا پلاس"}[(i+j)%3],
                "کارکرد خودرو"=>(42000+i*500+j*120).ToString(CultureInfo.InvariantCulture),
                "سال ساخت خودرو"=>"1400",
                "نوع و گرید روغن موتور"=>"10W-40",
                "کارکرد سرویس بعدی (کیلومتر)"=>(47000+i*500+j*120).ToString(CultureInfo.InvariantCulture),
                _=>""
            };
            if(!WorkspaceCatalog.ValidField(definition,value))return null;
            snapshots.Add(new(field.Id,field.Label,field.Type,field.Required,options,value));
        }
        return snapshots.ToArray();
    }
}
#endif
