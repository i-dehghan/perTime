using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PerTime.Identity.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class InitialOtpChallenges : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "identity");

            migrationBuilder.CreateTable(
                name: "otp_challenges",
                schema: "identity",
                columns: table => new
                {
                    destination_digest = table.Column<byte[]>(type: "bytea", nullable: false),
                    challenge_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code_digest = table.Column<byte[]>(type: "bytea", nullable: false),
                    issued_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    next_send_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    failed_attempts = table.Column<int>(type: "integer", nullable: false),
                    consumed = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_otp_challenges", x => x.destination_digest);
                    table.CheckConstraint("otp_code_digest_size", "octet_length(code_digest) = 32");
                    table.CheckConstraint("otp_destination_digest_size", "octet_length(destination_digest) = 32");
                    table.CheckConstraint("otp_failed_attempts_range", "failed_attempts BETWEEN 0 AND 5");
                    table.CheckConstraint("otp_send_window", "issued_at < next_send_at AND next_send_at < expires_at");
                });

            migrationBuilder.CreateIndex(
                name: "IX_otp_challenges_challenge_id",
                schema: "identity",
                table: "otp_challenges",
                column: "challenge_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_otp_challenges_expires_at",
                schema: "identity",
                table: "otp_challenges",
                column: "expires_at");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "otp_challenges",
                schema: "identity");
        }
    }
}
