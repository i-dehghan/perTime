using Npgsql;

namespace PerTime.Api
{
    internal static class SandboxPaymentConfiguration
    {
        public static bool Enabled(IConfiguration configuration,IWebHostEnvironment environment)
        {
            if(!configuration.GetValue<bool>("Payments:SandboxEnabled"))return false;
            if(!environment.IsDevelopment()&&!environment.IsStaging())
                throw new InvalidOperationException("Sandbox payments cannot be enabled in Production.");
            NpgsqlConnectionStringBuilder db;
            try{db=new(configuration.GetConnectionString("PerTime")??"");}
            catch(ArgumentException){throw new InvalidOperationException("Sandbox payments require an isolated PostgreSQL database.");}
            if(db.Host is not ("127.0.0.1" or "localhost" or "::1")||
               db.Database is not {Length:>0} name||
               !(name.StartsWith("pertime_sandbox_",StringComparison.Ordinal)||name.StartsWith("pertime_test_",StringComparison.Ordinal))||
               configuration.GetValue<bool>("Kavenegar:OtpEnabled")||configuration.GetValue<bool>("Kavenegar:ReminderEnabled")||
               configuration.GetValue<bool>("Kavenegar:ReconciliationEnabled"))
                throw new InvalidOperationException("Sandbox payments require isolated loopback PostgreSQL and disabled external SMS.");
            return true;
        }
    }
}
