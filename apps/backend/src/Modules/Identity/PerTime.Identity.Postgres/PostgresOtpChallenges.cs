using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;

namespace PerTime.Identity.Postgres;

public sealed class PostgresOtpChallenges : IOtpChallenges
{
    private readonly IDbContextFactory<IdentityDbContext> contexts;
    private readonly TimeProvider clock;
    private readonly byte[] key;

    public PostgresOtpChallenges(
        IDbContextFactory<IdentityDbContext> contexts, TimeProvider clock, ReadOnlySpan<byte> key)
    {
        if (key.Length < 32)
        {
            throw new ArgumentException("The OTP key must have at least 32 bytes.", nameof(key));
        }

        this.contexts = contexts;
        this.clock = clock;
        this.key = key.ToArray();
    }

    public async Task<PendingOtpDelivery?> TryIssueAsync(
        IranianMobileNumber destination, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var challenge = OtpChallenge.Issue(now, key, out var code);
        var destinationDigest = HashDestination(destination);
        var codeDigest = challenge.Digest.ToArray();

        await using var database = await contexts.CreateDbContextAsync(cancellationToken);
        var written = await database.Database.ExecuteSqlAsync($"""
            INSERT INTO identity.otp_challenges (
                destination_digest, challenge_id, code_digest, issued_at, expires_at,
                next_send_at, failed_attempts, consumed)
            VALUES (
                {destinationDigest}, {challenge.Id}, {codeDigest}, {now}, {challenge.ExpiresAt},
                {challenge.NextSendAt}, 0, false)
            ON CONFLICT (destination_digest) DO UPDATE SET
                challenge_id = EXCLUDED.challenge_id, code_digest = EXCLUDED.code_digest,
                issued_at = EXCLUDED.issued_at, expires_at = EXCLUDED.expires_at,
                next_send_at = EXCLUDED.next_send_at,
                failed_attempts = CASE WHEN otp_challenges.consumed OR
                    otp_challenges.expires_at <= EXCLUDED.issued_at THEN 0
                    ELSE otp_challenges.failed_attempts END,
                consumed = false
            WHERE otp_challenges.next_send_at <= EXCLUDED.issued_at
              AND (otp_challenges.failed_attempts < 5 OR otp_challenges.consumed
                   OR otp_challenges.expires_at <= EXCLUDED.issued_at)
            """, cancellationToken);

        return written == 1 ? new PendingOtpDelivery(challenge.Id, code) : null;
    }

    public async Task<bool> TryConsumeAsync(
        IranianMobileNumber destination, Guid challengeId, string? code,
        CancellationToken cancellationToken)
    {
        var destinationDigest = HashDestination(destination);
        await using var database = await contexts.CreateDbContextAsync(cancellationToken);
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);

        var rows = await database.OtpChallenges.FromSql($"""
            SELECT * FROM identity.otp_challenges
            WHERE destination_digest = {destinationDigest} AND challenge_id = {challengeId}
            FOR UPDATE
            """).ToListAsync(cancellationToken);
        var row = rows.SingleOrDefault();
        if (row is null)
        {
            return false;
        }

        var challenge = OtpChallenge.Restore(
            row.ChallengeId, row.IssuedAt, row.CodeDigest, row.FailedAttempts, row.Consumed);
        var accepted = challenge.TryConsume(code, clock.GetUtcNow(), key);
        row.FailedAttempts = challenge.FailedAttempts;
        row.Consumed = challenge.Consumed;

        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return accepted;
    }

    private byte[] HashDestination(IranianMobileNumber destination)
    {
        return HMACSHA256.HashData(key, Encoding.ASCII.GetBytes("otp-destination:" + destination.CanonicalValue));
    }
}
