#if LOCAL_ACCEPTANCE
using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PerTime.Identity;

// Explicit machine-local acceptance data. Never compiled into the product release.
internal static class WorkspaceScenario
{
    internal const string FileName="pertime.local-scenario.json";
    private sealed record Person(string Mobile,string FirstName,string LastName);
    private sealed record Scenario(Person Customer,Person Barber,Person AutoMaintenance);
    private sealed record AccountRow(string Id,string DisplayName);
    private sealed record Fixture(string Kind,Person Owner,string Name,string Category,string End,(string Name,int Days)[] Services);
    public static async Task ImportAsync(WorkspaceDb db,string path)
    {
        if(!File.Exists(path))return;
        // Parse and validate before touching any existing data. Never log the input.
        Scenario input;
        try
        {
            if(new FileInfo(path).Length>16*1024)throw new FormatException();
            input=JsonSerializer.Deserialize<Scenario>(await File.ReadAllTextAsync(path),new JsonSerializerOptions{PropertyNameCaseInsensitive=true})??throw new FormatException();
            var people=new[]{input.Customer,input.Barber,input.AutoMaintenance};
            if(people.Any(p=>p is null||!IranianMobileNumber.TryParse(p.Mobile,out _)||!ValidName(p.FirstName)||!ValidName(p.LastName)))throw new FormatException();
            if(people.Select(p=>Canonical(p.Mobile)).Distinct().Count()!=3||people.Any(p=>Canonical(p.Mobile)=="+989000009999"))throw new FormatException();
        }
        catch(Exception ex) when(ex is JsonException or FormatException or IOException)
        {
            throw new InvalidOperationException("The private local scenario file is invalid. No scenario data was imported.");
        }
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS LocalScenarioImports(Id INTEGER PRIMARY KEY CHECK(Id=1))");
        await using var tx=await db.Database.BeginTransactionAsync();
        if(await db.Database.SqlQueryRaw<int>("SELECT Id AS Value FROM LocalScenarioImports WHERE Id=1").AnyAsync()){await tx.CommitAsync();return;}
        var customer=await Account(db,input.Customer);
        Fixture[] fixtures=
        [
            new("barber",input.Barber,"آرایشگاه مردانه سرو","آرایشگاه","19:00",[("پیرایش داماد",90),("اصلاح ساده",30),("آنکادر",14),("اصلاح ریش",14),("پاکسازی پوست صورت",30)]),
            new("auto-maintenance",input.AutoMaintenance,"مرکز تعویض روغن راه روشن","تعویض روغن و سرویس خودرو","20:00",[("تعویض روغن موتور",90),("تعویض فیلتر روغن",90),("تعویض شمع",365),("تعویض فیلتر هوا",90),("تنظیم باد لاستیک",30),("تعویض فیلتر کابین",180),("بازدید مایعات خودرو",30)])
        ];
        foreach(var fixture in fixtures)
        {
            var owner=await Account(db,fixture.Owner);
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoCategories(Name) VALUES({fixture.Category}) ON CONFLICT(Name) DO NOTHING");
            int cat=await db.Database.SqlQuery<int>($"SELECT Id AS Value FROM DemoCategories WHERE Name={fixture.Category}").SingleAsync();
            int business=await db.Database.SqlQuery<int>($"SELECT Id AS Value FROM DemoBusinesses WHERE Owner={owner.Id} AND Name={fixture.Name} ORDER BY Id LIMIT 1").SingleOrDefaultAsync();
            if(business==0)
            {
                await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoBusinesses(Owner,Name) VALUES({owner.Id},{fixture.Name})");
                business=await db.Database.SqlQueryRaw<int>("SELECT last_insert_rowid() AS Value").SingleAsync();
                await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoBusinessProfiles(BusinessId,FirstName,LastName,Province,City,Address,CategoryId) VALUES({business},{fixture.Owner.FirstName},{fixture.Owner.LastName},{""},{""},{""},{cat})");
            }
            else if(!await db.Database.SqlQuery<int>($"SELECT BusinessId AS Value FROM DemoBusinessProfiles WHERE BusinessId={business} AND CategoryId={cat}").AnyAsync())
                throw new InvalidOperationException("The existing local scenario business has another category. Existing data was preserved.");
            foreach(var service in fixture.Services)
                await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoServices(BusinessId,CategoryId,Name,IntervalDays) SELECT {business},{cat},{service.Name},{service.Days} WHERE NOT EXISTS(SELECT 1 FROM DemoServices WHERE BusinessId={business} AND Name={service.Name})");
            if(fixture.Kind=="auto-maintenance")
            {
                (string Label,string Type,bool Required)[] fields=
                [
                    ("مدل خودرو","text",true),("کارکرد خودرو","number",true),("سال ساخت خودرو","number",false),
                    ("نوع و گرید روغن موتور","text",false),("کارکرد سرویس بعدی (کیلومتر)","number",false),("توضیحات فنی خودرو","text",false)
                ];
                foreach(var field in fields)
                    await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoFieldDefinitions(CategoryId,Label,Type,Required,OptionsJson) VALUES({cat},{field.Label},{field.Type},{field.Required},{"[]"}) ON CONFLICT(CategoryId,Label) DO NOTHING");
                // Upgrade only the original optional mileage fixture; historical visit snapshots are immutable.
                await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE DemoFieldDefinitions SET Required=1 WHERE CategoryId={cat} AND Label={"کارکرد خودرو"} AND Type={"number"} AND OptionsJson={"[]"} AND Required=0");
            }
            var weekly=new WorkspaceSchedules.Schedule(Enumerable.Range(0,7).Select(_=>new WorkspaceSchedules.Day(true,"10:00",fixture.End,false,"15:00","18:00")).ToArray(),[]);
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DemoWorkSchedules(BusinessId,ScheduleJson) VALUES({business},{JsonSerializer.Serialize(weekly)}) ON CONFLICT(BusinessId) DO NOTHING");
            await WorkspacePhotos.SeedAsync(db,business,fixture.Kind);
            // Create an invitation only. The customer must explicitly grant consent using the existing flow.
            var national="0"+Canonical(input.Customer.Mobile)[3..];
            var now=DateTime.UtcNow.ToString("O",CultureInfo.InvariantCulture);
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO LocalBusinessRelationships(BusinessId,Mobile,State,RequestedUtc) VALUES({business},{national},'pending',{now}) ON CONFLICT(BusinessId,Mobile) DO NOTHING");
        }
        await db.Database.ExecuteSqlRawAsync("INSERT INTO LocalScenarioImports(Id) VALUES(1)");
        await tx.CommitAsync();
        Console.WriteLine("Private local appointment scenario imported; customer invitations await acceptance.");
    }
    private static bool ValidName(string? name)=>!string.IsNullOrWhiteSpace(name)&&name.Length<=80&&!name.Any(char.IsControl);
    private static string Canonical(string mobile)=>IranianMobileNumber.TryParse(mobile,out var value)?value.CanonicalValue:throw new FormatException();
    private static async Task<AccountRow> Account(WorkspaceDb db,Person person)
    {
        var mobile=Canonical(person.Mobile);
        var name=person.FirstName.Trim()+" "+person.LastName.Trim();
        var id=Guid.NewGuid().ToString();
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO LocalAcceptanceAccounts(Id,Mobile,DisplayName) VALUES({id},{mobile},{name}) ON CONFLICT(Mobile) DO UPDATE SET DisplayName=excluded.DisplayName WHERE LocalAcceptanceAccounts.DisplayName='کاربر پرتایم'");
        return await db.Database.SqlQuery<AccountRow>($"SELECT Id,DisplayName FROM LocalAcceptanceAccounts WHERE Mobile={mobile}").SingleAsync();
    }
}
#endif
