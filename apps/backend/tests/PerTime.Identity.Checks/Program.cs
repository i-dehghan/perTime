using System.Security.Cryptography;
using PerTime.Identity;

var now = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
var key = RandomNumberGenerator.GetBytes(32);

Check(IranianMobileNumber.TryParse("۰۹۱۲-۰۰۰۰۰۰۰", out var national), "Persian digits parse");
Check(IranianMobileNumber.TryParse("00989120000000", out var international), "International prefix parses");
Check(national == international && national?.CanonicalValue == "+989120000000", "Equivalent inputs normalize identically");

var challenge = OtpChallenge.Issue(now, key, out var code);
Check(code.Length == 6 && code.All(char.IsAsciiDigit), "OTP has six digits");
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

static void Check(bool condition, string description)
{
    if (!condition)
    {
        throw new InvalidOperationException(description);
    }
}
