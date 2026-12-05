using Microsoft.EntityFrameworkCore;

namespace PerTime.Identity.Postgres;

public sealed class IdentityDbContext(DbContextOptions<IdentityDbContext> options) : DbContext(options)
{
    internal DbSet<OtpChallengeRow> OtpChallenges => Set<OtpChallengeRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<OtpChallengeRow>(entity =>
        {
            entity.ToTable("otp_challenges", "identity", table =>
            {
                table.HasCheckConstraint("otp_destination_digest_size", "octet_length(destination_digest) = 32");
                table.HasCheckConstraint("otp_code_digest_size", "octet_length(code_digest) = 32");
                table.HasCheckConstraint("otp_failed_attempts_range", "failed_attempts BETWEEN 0 AND 5");
                table.HasCheckConstraint("otp_send_window",
                    "issued_at < next_send_at AND next_send_at < expires_at");
            });
            entity.HasKey(row => row.DestinationDigest);
            entity.HasIndex(row => row.ChallengeId).IsUnique();
            entity.HasIndex(row => row.ExpiresAt);
            entity.Property(row => row.DestinationDigest).HasColumnName("destination_digest");
            entity.Property(row => row.ChallengeId).HasColumnName("challenge_id");
            entity.Property(row => row.CodeDigest).HasColumnName("code_digest");
            entity.Property(row => row.IssuedAt).HasColumnName("issued_at");
            entity.Property(row => row.ExpiresAt).HasColumnName("expires_at");
            entity.Property(row => row.NextSendAt).HasColumnName("next_send_at");
            entity.Property(row => row.FailedAttempts).HasColumnName("failed_attempts");
            entity.Property(row => row.Consumed).HasColumnName("consumed");
        });
    }
}

internal sealed class OtpChallengeRow
{
    public required byte[] DestinationDigest { get; init; }
    public Guid ChallengeId { get; init; }
    public required byte[] CodeDigest { get; init; }
    public DateTimeOffset IssuedAt { get; init; }
    public DateTimeOffset ExpiresAt { get; init; }
    public DateTimeOffset NextSendAt { get; init; }
    public int FailedAttempts { get; set; }
    public bool Consumed { get; set; }
}
