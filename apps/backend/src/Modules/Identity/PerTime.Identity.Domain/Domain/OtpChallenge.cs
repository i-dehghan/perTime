using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace PerTime.Identity;

public sealed class OtpChallenge
{
    private static readonly TimeSpan Validity = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan ResendCooldown = TimeSpan.FromSeconds(60);
    private const int MaximumAttempts = 5;
    public const int CodeLength = 4;

    private readonly object gate = new();
    private readonly byte[] digest;
    private int failedAttempts;
    private bool consumed;

    private OtpChallenge(Guid id, DateTimeOffset issuedAt, byte[] digest)
    {
        Id = id;
        ExpiresAt = issuedAt + Validity;
        NextSendAt = issuedAt + ResendCooldown;
        this.digest = digest;
    }

    public Guid Id { get; }
    public DateTimeOffset ExpiresAt { get; }
    public DateTimeOffset NextSendAt { get; }

    internal ReadOnlyMemory<byte> Digest => digest;
    internal int FailedAttempts => failedAttempts;
    internal bool Consumed => consumed;

    internal static OtpChallenge Restore(
        Guid id, DateTimeOffset issuedAt, byte[] digest, int failedAttempts, bool consumed)
    {
        return new OtpChallenge(id, issuedAt, digest)
        {
            failedAttempts = failedAttempts,
            consumed = consumed
        };
    }

    public static OtpChallenge Issue(
        DateTimeOffset issuedAt, ReadOnlySpan<byte> key, out string code)
    {
        if (key.Length < 32)
        {
            throw new ArgumentException("The OTP key must have at least 32 bytes.", nameof(key));
        }

        var id = Guid.NewGuid();
        code = RandomNumberGenerator.GetInt32(10_000).ToString("D4", CultureInfo.InvariantCulture);
        return new OtpChallenge(id, issuedAt, ComputeDigest(id, code, key));
    }

    public bool TryConsume(string? candidate, DateTimeOffset now, ReadOnlySpan<byte> key)
    {
        lock (gate)
        {
            if (consumed || now >= ExpiresAt || failedAttempts >= MaximumAttempts)
            {
                return false;
            }

            if (candidate is { Length: CodeLength } &&
                !candidate.AsSpan().ContainsAnyExceptInRange('0', '9') &&
                CryptographicOperations.FixedTimeEquals(digest, ComputeDigest(Id, candidate, key)))
            {
                consumed = true;
                return true;
            }

            failedAttempts++;
            return false;
        }
    }

    private static byte[] ComputeDigest(Guid id, string code, ReadOnlySpan<byte> key)
    {
        Span<byte> message = stackalloc byte[16 + CodeLength];
        id.TryWriteBytes(message);
        Encoding.ASCII.GetBytes(code, message[16..]);
        return HMACSHA256.HashData(key, message);
    }
}
