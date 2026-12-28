using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using PerTime.Identity.Postgres;
using PerTime.Operations.Postgres;

namespace PerTime.Api;

/// <summary>Source-development launcher only. Never compiled into the release image.</summary>
public static class LocalAcceptanceBootstrap
{
    private const string DatabaseName = "pertime_sandbox_delivery";
    private const string DockerImage = "postgres:17.12";
    private static readonly string[] ExternalFlags =
        ["Kavenegar:OtpEnabled", "Kavenegar:ReminderEnabled", "Kavenegar:ReconciliationEnabled", "Workspace:Enabled", "Demo:Enabled"];

    public static async Task<SandboxAuthentication> ConfigureAsync(WebApplicationBuilder builder)
    {
        if (!builder.Environment.IsDevelopment())
            throw new InvalidOperationException("Automatic local acceptance is restricted to Development.");
        // Optional machine-local file, excluded from Git. Normal launch needs no shell variables.
        builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: false);
        if (!builder.Configuration.GetValue<bool>("LocalAcceptance:TestOtpEnabled"))
            throw new InvalidOperationException("For real PostgreSQL OTP use the regular configured PostgreSQL host; automatic acceptance is fixture-only.");
        if (ExternalFlags.Any(flag => builder.Configuration.GetValue<bool>(flag)))
            throw new InvalidOperationException("Local acceptance requires legacy workspace and all external SMS features disabled.");
        Console.WriteLine("Preparing the isolated local acceptance database (first start may take a moment).");
        var state = LoadOrCreateState(builder.Configuration["LocalAcceptance:StateDirectory"]);
        var configured = builder.Configuration.GetConnectionString("PerTime");
        string connection;
        if (string.IsNullOrWhiteSpace(configured))
            connection = await EnsureDockerDatabaseAsync(state);
        else
            connection = await EnsureConfiguredDatabaseAsync(configured);

        // These are process-local overrides only, never persisted to appsettings.
        builder.Configuration["ConnectionStrings:PerTime"] = connection;
        builder.Configuration["Identity:OtpKey"] = state.OtpKey;
        builder.Configuration["Identity:SandboxEnabled"] = "true";
        builder.Configuration["Payments:SandboxEnabled"] = "true";
        var sandbox = SandboxAuthenticationConfiguration.Configure(builder.Configuration, builder.Environment)
            ?? throw new InvalidOperationException("Local acceptance authentication configuration failed.");

        await using (var identity = new IdentityDbContext(new DbContextOptionsBuilder<IdentityDbContext>().UseNpgsql(connection).Options))
            await identity.Database.MigrateAsync();
        await using (var operations = new OperationsDbContext(OperationsDbContext.Configure(new(), connection).Options))
            await operations.Database.MigrateAsync();
        await SeedAsync(connection);
        Console.WriteLine("Local acceptance database is ready; generated OTP and test checkout enabled. No real SMS or payment.");
        return sandbox.AdminPasswordEnabled ? sandbox : SandboxAuthentication.CreateLocalAcceptanceAdministrator();
    }

    private static State LoadOrCreateState(string? overrideDirectory)
    {
        var directory = overrideDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PerTime", "Acceptance");
        Directory.CreateDirectory(directory);
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        var path = Path.Combine(directory, "local-v1.json");
        if (File.Exists(path))
        {
            var existing = JsonSerializer.Deserialize<State>(File.ReadAllText(path))
                ?? throw new InvalidOperationException("Invalid private local acceptance state.");
            if (!Regex.IsMatch(existing.Id, "^[a-f0-9]{16}$") ||
                string.IsNullOrWhiteSpace(existing.DatabasePassword) || string.IsNullOrWhiteSpace(existing.OtpKey))
                throw new InvalidOperationException("Invalid private local acceptance state.");
            return existing;
        }
        var state = new State(Convert.ToHexString(RandomNumberGenerator.GetBytes(8)).ToLowerInvariant(),
            Convert.ToHexString(RandomNumberGenerator.GetBytes(24)), Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
        // CreateNew avoids overwriting an existing credential file.
        var fileOptions = new FileStreamOptions { Access = FileAccess.Write, Mode = FileMode.CreateNew, Share = FileShare.None };
        if (!OperatingSystem.IsWindows())
            fileOptions.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        using var stream = new FileStream(path, fileOptions);
        JsonSerializer.Serialize(stream, state);
        return state;
    }

    private static async Task<string> EnsureConfiguredDatabaseAsync(string configured)
    {
        var settings = new NpgsqlConnectionStringBuilder(configured);
        if (settings.Host is not ("localhost" or "127.0.0.1" or "::1"))
            throw new InvalidOperationException("Local acceptance never connects to a remote PostgreSQL server.");
        // A non-sandbox name is never used for application data. Create a separate
        // database on the local server using the configured role, not the existing DB.
        var database = settings.Database is { } name && name.StartsWith("pertime_sandbox_", StringComparison.Ordinal)
            ? name : DatabaseName;
        if (!Regex.IsMatch(database, "^pertime_sandbox_[a-z0-9_]+$"))
            throw new InvalidOperationException("Invalid local acceptance database name.");
        settings.Database = "postgres";
        await using (var admin = new NpgsqlConnection(settings.ConnectionString))
        {
            await admin.OpenAsync();
            await using var verify = new NpgsqlCommand("select inet_server_addr()::text", admin);
            var server = await verify.ExecuteScalarAsync() as string;
            if (server is not ("127.0.0.1/32" or "127.0.0.1" or "::1/128" or "::1"))
                throw new InvalidOperationException("Configured PostgreSQL must itself listen on loopback. A remote or bridged server is not accepted by this path.");
            await using var exists = new NpgsqlCommand("select exists(select 1 from pg_database where datname=@name)", admin);
            exists.Parameters.AddWithValue("name", database);
            if (!(bool)(await exists.ExecuteScalarAsync())!)
            {
                // PostgreSQL does not permit a parameter for a database identifier.
                // The strict prefix/character allowlist above makes this identifier safe.
                await using var create = new NpgsqlCommand($"CREATE DATABASE \"{database}\"", admin);
                try { await create.ExecuteNonQueryAsync(); }
                catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.DuplicateDatabase) { }
            }
        }
        settings.Database = database;
        return settings.ConnectionString;
    }

    private static async Task<string> EnsureDockerDatabaseAsync(State state)
    {
        // This name and label are derived from private random machine state. Never
        // reuse an arbitrary existing container or expose PostgreSQL outside loopback.
        var explicitHost=Environment.GetEnvironmentVariable("DOCKER_HOST");
        if (!string.IsNullOrWhiteSpace(explicitHost) && !IsLocalDockerEndpoint(explicitHost))
            throw new InvalidOperationException("Automatic acceptance never starts containers on a remote Docker daemon.");
        var endpoint=await DockerAsync(["context","inspect","--format","{{.Endpoints.docker.Host}}"]);
        if (endpoint.Code!=0 || !IsLocalDockerEndpoint(endpoint.Output.Trim()))
            throw new InvalidOperationException("Automatic acceptance requires a local Docker Desktop or Unix socket context.");
        var name = "pertime-acceptance-" + state.Id;
        var inspect = await DockerAsync(["container", "inspect", "--format", "{{index .Config.Labels \"io.pertime.acceptance\"}}", name]);
        if (inspect.Code != 0)
        {
            var create = await DockerAsync(["run", "--detach", "--name", name,
                "--label", "io.pertime.acceptance=" + state.Id,
                "--publish", "127.0.0.1::5432", "--volume", name + "-data:/var/lib/postgresql/data",
                "-e", "POSTGRES_DB=" + DatabaseName, "-e", "POSTGRES_USER=pertime_local",
                "-e", "POSTGRES_PASSWORD", DockerImage], state.DatabasePassword);
            if (create.Code != 0)
                throw new InvalidOperationException("Could not start the dedicated local PostgreSQL container. Start Docker Desktop or set a local PostgreSQL connection in appsettings.Local.json.");
        }
        else
        {
            if (inspect.Output.Trim() != state.Id)
                throw new InvalidOperationException("Local acceptance container ownership could not be verified.");
            var running = await DockerAsync(["container", "inspect", "--format", "{{.State.Running}}", name]);
            if (running.Code != 0 || (running.Output.Trim() != "true" && (await DockerAsync(["start", name])).Code != 0))
                throw new InvalidOperationException("Could not start the existing local acceptance container.");
        }
        var binding = await DockerAsync(["port", name, "5432/tcp"]);
        var match = Regex.Match(binding.Output.Trim(), "^127\\.0\\.0\\.1:([0-9]{1,5})$");
        if (binding.Code != 0 || !match.Success || !int.TryParse(match.Groups[1].Value, out var port) || port is < 1 or > 65535)
            throw new InvalidOperationException("The dedicated local database port was not bound exclusively to loopback.");
        var settings = new NpgsqlConnectionStringBuilder
        {
            Host = "127.0.0.1", Port = port, Database = DatabaseName, Username = "pertime_local",
            Password = state.DatabasePassword, Timeout = 3
        };
        for (var attempt = 0; attempt < 60; attempt++)
        {
            await using var check = new NpgsqlConnection(settings.ConnectionString);
            try { await check.OpenAsync(); return settings.ConnectionString; }
            catch (NpgsqlException) when (attempt < 59) { await Task.Delay(TimeSpan.FromSeconds(1)); }
        }
        throw new InvalidOperationException("The dedicated local PostgreSQL container did not become ready.");
    }

    private static bool IsLocalDockerEndpoint(string endpoint) =>
        endpoint.StartsWith("unix:///", StringComparison.Ordinal) ||
        endpoint.StartsWith("npipe:////./pipe/", StringComparison.OrdinalIgnoreCase);

    private static async Task<(int Code,string Output)> DockerAsync(string[] args, string? password = null)
    {
        try
        {
            var start = new ProcessStartInfo("docker") { RedirectStandardOutput = true, RedirectStandardError = true,
                UseShellExecute = false, CreateNoWindow = true };
            foreach (var arg in args) start.ArgumentList.Add(arg);
            if (password is not null) start.Environment["POSTGRES_PASSWORD"] = password;
            using var process = Process.Start(start) ?? throw new InvalidOperationException("Docker could not be started.");
            var output = process.StandardOutput.ReadToEndAsync();
            var error = process.StandardError.ReadToEndAsync();
            using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(5));
            try { await process.WaitForExitAsync(timeout.Token); }
            catch (OperationCanceledException) { process.Kill(entireProcessTree:true); throw new InvalidOperationException("Local Docker startup timed out."); }
            await error; // Never include Docker stderr in a log that may reveal host configuration.
            return (process.ExitCode, await output);
        }
        catch (System.ComponentModel.Win32Exception)
        {
            throw new InvalidOperationException("Docker Desktop is required when no local PostgreSQL connection is configured. Start Docker Desktop, or set a local connection in appsettings.Local.json.");
        }
    }

    private static async Task SeedAsync(string connection)
    {
        await using var db = new NpgsqlConnection(connection);
        await db.OpenAsync();
        await using var tx = await db.BeginTransactionAsync();
        await using (var lockCommand = new NpgsqlCommand("SELECT pg_advisory_xact_lock(706377241836001)", db, tx))
            await lockCommand.ExecuteNonQueryAsync();
        await using (var installed = new NpgsqlCommand("SELECT EXISTS (SELECT 1 FROM pertime.initial_admin_audit WHERE \"Id\"=1 AND \"AccountId\"='53300000-0000-4000-8000-000000000099')", db, tx))
            if ((bool)(await installed.ExecuteScalarAsync())!) { await tx.CommitAsync(); return; }
        using var resource = typeof(LocalAcceptanceBootstrap).Assembly.GetManifestResourceStream("PerTime.LocalAcceptance.Seed.sql")
            ?? throw new InvalidOperationException("Local acceptance seed resource is missing.");
        using var reader = new StreamReader(resource);
        var sql = await reader.ReadToEndAsync();
        const string begin = "-- BEGIN ACCEPTANCE SEED BODY";
        const string end = "-- END ACCEPTANCE SEED BODY";
        var first = sql.IndexOf(begin,StringComparison.Ordinal);
        var last = sql.IndexOf(end,StringComparison.Ordinal);
        if (first < 0 || last <= first) throw new InvalidOperationException("Local acceptance seed resource is invalid.");
        // The script's psql wrapper independently checks database/socket address.
        // This entry point already verified the dedicated native database or owned
        // isolated Docker container and uses the same transaction, lock and marker.
        await using var seed = new NpgsqlCommand(sql[(first + begin.Length)..last], db, tx) { CommandTimeout = 60 };
        await seed.ExecuteNonQueryAsync();
        await tx.CommitAsync();
    }

    private sealed record State(string Id,string DatabasePassword,string OtpKey);
}
