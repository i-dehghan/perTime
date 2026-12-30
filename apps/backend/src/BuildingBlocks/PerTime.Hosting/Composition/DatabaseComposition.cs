using Microsoft.EntityFrameworkCore;
using PerTime.Operations;
using PerTime.Operations.Postgres;

namespace PerTime.Api;

public static class DatabaseComposition
{
    public static bool AddOperationsPersistence(this IServiceCollection services, IConfiguration configuration, IWebHostEnvironment environment)
    {
        if(configuration.GetConnectionString("PerTime") is {Length:>0} operationsConnection)
            services.AddDbContext<OperationsDbContext>(options=>options.UseNpgsql(operationsConnection,npgsql=>npgsql.MigrationsHistoryTable("__PerTimeOperationsMigrationsHistory")));
        var sandboxPayments=SandboxPaymentConfiguration.Enabled(configuration,environment);
        if(sandboxPayments)
        {
            services.AddScoped<SandboxPayments>();
            services.AddScoped<ISandboxPayments>(sp => sp.GetRequiredService<SandboxPayments>());
            services.AddScoped<SandboxCheckoutUseCases>();
        }
        return sandboxPayments;
    }
}
