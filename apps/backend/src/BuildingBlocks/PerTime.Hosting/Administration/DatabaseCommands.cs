using Microsoft.EntityFrameworkCore;
using PerTime.Identity;
using PerTime.Identity.Postgres;
using PerTime.Operations;
using PerTime.Operations.Postgres;

namespace PerTime.Api;

public static class DatabaseCommands
{
    public static async Task<bool> TryRunAsync(WebApplicationBuilder builder, bool migrateIdentity, bool migrateOperations, bool bootstrapAdmin)
    {
        if(bootstrapAdmin)
        {
            if(!builder.Configuration.GetValue<bool>("Release:AllowInitialAdminBootstrap"))
                throw new InvalidOperationException("Explicit operator approval is required for initial administrator provisioning.");
            if(!IranianMobileNumber.TryParse(builder.Configuration["Release:InitialAdminMobile"],out var mobile))
                throw new InvalidOperationException("An existing verified account mobile must be configured.");
            var connection=builder.Configuration.GetConnectionString("PerTime")??throw new InvalidOperationException("Set the approved target PostgreSQL connection.");
            await using var db=new OperationsDbContext(OperationsDbContext.Configure(new DbContextOptionsBuilder<OperationsDbContext>(),connection).Options);
            var outcome=await new InitialAdminProvisioner(db,TimeProvider.System).BootstrapAsync(mobile!.CanonicalValue,default);
            if(outcome is not (InitialAdminOutcome.Created or InitialAdminOutcome.AlreadyProvisioned))
                throw new InvalidOperationException("Initial administrator provisioning refused; no role was changed.");
            Console.WriteLine(outcome==InitialAdminOutcome.Created?"Initial administrator provisioned.":"Initial administrator already provisioned.");
            return true;
        }
        if(migrateOperations)
        {
            if(!builder.Environment.IsDevelopment())throw new InvalidOperationException("The local migration command requires Development.");
            var connection=builder.Configuration.GetConnectionString("PerTime")??throw new InvalidOperationException("Set the local PerTime database connection.");
            await using var db=new OperationsDbContext(OperationsDbContext.Configure(new DbContextOptionsBuilder<OperationsDbContext>(),connection).Options);
            await db.Database.MigrateAsync();
            return true;
        }
        if (migrateIdentity)
        {
            if (!builder.Environment.IsDevelopment())
            {
                throw new InvalidOperationException("The local migration command requires Development.");
            }

            var connection = builder.Configuration.GetConnectionString("PerTime")
                ?? throw new InvalidOperationException("Set the local PerTime database connection.");
            var options = new DbContextOptionsBuilder<IdentityDbContext>().UseNpgsql(connection).Options;
            await using var database = new IdentityDbContext(options);
            await database.Database.MigrateAsync();
            return true;
        }
        return false;
    }
}
