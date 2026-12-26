using System.Security.Cryptography;
using PerTime.Identity;
using PerTime.Identity.Postgres;
using Microsoft.EntityFrameworkCore;

var now = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
var key = RandomNumberGenerator.GetBytes(32);

Check(IranianMobileNumber.TryParse("۰۹۱۲-۰۰۰۰۰۰۰", out var national), "Persian digits parse");
Check(IranianMobileNumber.TryParse("00989120000000", out var international), "International prefix parses");
Check(national == international && national?.CanonicalValue == "+989120000000", "Equivalent inputs normalize identically");
// Test identifiers are synthetic; no message is sent. The same normalizer is
// used by sign-in, invitation forms and seeded local accounts.
foreach (var value in new[] {"09000004001", "۰۹۰۰۰۰۰۴۰۰۱", "+٩٨٩٠٠٠٠٠٤٠٠١", "00989000004001", " 0900-000-4001 "})
    Check(IranianMobileNumber.TryParse(value, out var normalized) && normalized.CanonicalValue=="+989000004001", "Valid Iranian mobile formats normalize to one identity");
foreach (var invalid in new[] {"", "02112345678", "09400004001", "09600004001", "0900000400", "090000040011", "9000004001", "+449000004001", "09000004A01", "09000004\n001", new string('0',65)})
    Check(!IranianMobileNumber.TryParse(invalid, out _), "Invalid mobile format rejected");


var challenge = OtpChallenge.Issue(now, key, out var code);
Check(code.Length == 4 && code.All(char.IsAsciiDigit), "OTP has four digits");
Check(!challenge.TryConsume("123456", now, key), "Previous six-digit input rejected");
Check(challenge.NextSendAt == now.AddSeconds(60), "Resend cooldown");
Check(challenge.TryConsume(code, now.AddMinutes(5).AddTicks(-1), key), "Valid before expiry");
Check(!challenge.TryConsume(code, now.AddMinutes(5).AddTicks(-1), key), "Replay rejected");

var expired = OtpChallenge.Issue(now, key, out var expiredCode);
Check(!expired.TryConsume(expiredCode, now.AddMinutes(5), key), "Exact expiry boundary");

var limited = OtpChallenge.Issue(now, key, out var limitedCode);
for (var index = 0; index < 5; index++)
{
    Check(!limited.TryConsume("invalid", now, key), "Wrong attempt rejected");
}
Check(!limited.TryConsume(limitedCode, now, key), "Five wrong attempts lock the challenge");

var concurrent = OtpChallenge.Issue(now, key, out var concurrentCode);
var successes = 0;
Parallel.For(0, 20, _ =>
{
    if (concurrent.TryConsume(concurrentCode, now, key))
    {
        Interlocked.Increment(ref successes);
    }
});
Check(successes == 1, "Only one concurrent verification succeeds");

Console.WriteLine("Identity checks passed.");

if (args is ["--postgres"])
{
    await CheckPostgresAsync(Environment.GetEnvironmentVariable("ConnectionStrings__PerTime")
        ?? throw new InvalidOperationException("Set the isolated integration database connection."));
}

static async Task CheckPostgresAsync(string connection)
{
    using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
    var cancellation = timeout.Token;
    var options = new DbContextOptionsBuilder<IdentityDbContext>().UseNpgsql(connection).Options;
    var factory = new TestContextFactory(options);

    await using (var database = factory.CreateDbContext())
    {
        await database.Database.MigrateAsync(cancellation);
        await database.Database.MigrateAsync(cancellation);
    }

    var clock = new TestClock();
    var key = RandomNumberGenerator.GetBytes(32);
    var first = new PostgresOtpChallenges(factory, clock, key);
    var second = new PostgresOtpChallenges(factory, clock, key);
    var destination = Parse("09120000000");
    var otherDestination = Parse("09120000001");

    var deliveries = await Task.WhenAll(Enumerable.Range(0, 12).Select(index =>
        (index % 2 == 0 ? first : second).TryIssueAsync(destination, cancellation)));
    var delivery = deliveries.OfType<PendingOtpDelivery>().Single();
    Check(!await second.TryConsumeAsync(otherDestination, delivery.ChallengeId, delivery.Code, cancellation),
        "A challenge is bound to its destination");

    var accepted = await Task.WhenAll(Enumerable.Range(0, 12).Select(index =>
        (index % 2 == 0 ? first : second).TryConsumeAsync(destination, delivery.ChallengeId, delivery.Code, cancellation)));
    Check(accepted.Count(result => result) == 1, "Exactly one database-backed verification succeeds");

    clock.Now += TimeSpan.FromSeconds(59);
    Check(await second.TryIssueAsync(destination, cancellation) is null, "Resend blocked before cooldown");
    clock.Now += TimeSpan.FromSeconds(1);
    var replacement = await second.TryIssueAsync(destination, cancellation)
        ?? throw new InvalidOperationException("Resend must be allowed at the cooldown boundary.");
    Check(!await first.TryConsumeAsync(destination, delivery.ChallengeId, delivery.Code, cancellation),
        "Superseded challenge rejected");

    Check(!await first.TryConsumeAsync(destination, replacement.ChallengeId, "invalid", cancellation), "Wrong attempt before resend");
    clock.Now += TimeSpan.FromSeconds(60);
    replacement = await second.TryIssueAsync(destination, cancellation)
        ?? throw new InvalidOperationException("Resend must be allowed after one failure.");
    await Task.WhenAll(Enumerable.Range(0, 4).Select(index =>
        (index % 2 == 0 ? first : second).TryConsumeAsync(destination, replacement.ChallengeId, "invalid", cancellation)));
    Check(!await first.TryConsumeAsync(destination, replacement.ChallengeId, replacement.Code, cancellation),
        "Concurrent failed attempts persist across resend");
    clock.Now += TimeSpan.FromSeconds(60);
    Check(await second.TryIssueAsync(destination, cancellation) is null, "Locked challenge cannot bypass attempts by resending");
    clock.Now += TimeSpan.FromMinutes(5);
    Check(await second.TryIssueAsync(destination, cancellation) is not null, "Destination can recover after lock expiry");

    var expiring = await first.TryIssueAsync(otherDestination, cancellation)
        ?? throw new InvalidOperationException("The other destination must be eligible.");
    clock.Now += TimeSpan.FromMinutes(5);
    Check(!await second.TryConsumeAsync(otherDestination, expiring.ChallengeId, expiring.Code, cancellation),
        "Expired database-backed challenge rejected");
    clock.Now += TimeSpan.FromMinutes(1);
    var mailbox = new TestOtpDelivery();
    var login = new OtpLogin(first, mailbox);
    var challengeId = await login.RequestAsync(otherDestination, cancellation)
        ?? throw new InvalidOperationException("The test login must issue a challenge.");
    Check(mailbox.Count == 1, "The test delivery receives one issued code");
    Check(await login.RequestAsync(otherDestination, cancellation) is null && mailbox.Count == 1,
        "An early resend must not deliver another code");
    Check(await new OtpLogin(second, mailbox).VerifyAsync(
        otherDestination, challengeId, mailbox.TakeCode(), cancellation),
        "The delivered code verifies against a separate store instance");
    Console.WriteLine("PostgreSQL OTP checks passed.");
}

static IranianMobileNumber Parse(string input) =>
    IranianMobileNumber.TryParse(input, out var number)
        ? number
        : throw new InvalidOperationException("Invalid test fixture.");

static void Check(bool condition, string description)
{
    if (!condition)
    {
        throw new InvalidOperationException(description);
    }
}

internal sealed class TestClock : TimeProvider
{
    public DateTimeOffset Now { get; set; } = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => Now;
}

internal sealed class TestContextFactory(DbContextOptions<IdentityDbContext> options)
    : IDbContextFactory<IdentityDbContext>
{
    public IdentityDbContext CreateDbContext() => new(options);
}

internal sealed class TestOtpDelivery : IOtpDelivery
{
    private string? code;

    public int Count { get; private set; }

    public Task SendAsync(IranianMobileNumber destination, string code, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        this.code = code;
        Count++;
        return Task.CompletedTask;
    }

    public string TakeCode()
    {
        var delivered = code ?? throw new InvalidOperationException("No test code was delivered.");
        code = null;
        return delivered;
    }
}
