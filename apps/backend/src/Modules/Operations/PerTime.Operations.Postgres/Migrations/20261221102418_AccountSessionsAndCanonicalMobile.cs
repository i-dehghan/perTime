using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PerTime.Operations.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class AccountSessionsAndCanonicalMobile : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_relationship_mobile",
                schema: "pertime",
                table: "customer_relationships");

            migrationBuilder.DropCheckConstraint(
                name: "ck_account_mobile",
                schema: "pertime",
                table: "accounts");

            migrationBuilder.AlterColumn<string>(
                name: "Mobile",
                schema: "pertime",
                table: "customer_relationships",
                type: "character varying(13)",
                maxLength: 13,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(11)",
                oldMaxLength: 11);

            migrationBuilder.AlterColumn<string>(
                name: "Mobile",
                schema: "pertime",
                table: "accounts",
                type: "character varying(13)",
                maxLength: 13,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(11)",
                oldMaxLength: 11);

            // Existing Stage 32 national numbers already satisfy 09xxxxxxxxx.
            // Expand then convert without deleting or replacing any rows.
            migrationBuilder.Sql("""
                UPDATE pertime.accounts SET "Mobile" = '+98' || substring("Mobile" FROM 2) WHERE "Mobile" ~ '^09[0-9]{9}$';
                UPDATE pertime.customer_relationships SET "Mobile" = '+98' || substring("Mobile" FROM 2) WHERE "Mobile" ~ '^09[0-9]{9}$';
                """);

            migrationBuilder.CreateTable(
                name: "account_sessions",
                schema: "pertime",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    Role = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    TokenDigest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    IssuedUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ExpiresUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    RevokedUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_account_sessions", x => x.Id);
                    table.CheckConstraint("ck_account_session_dates", "\"ExpiresUtc\" > \"IssuedUtc\" AND (\"RevokedUtc\" IS NULL OR \"RevokedUtc\" >= \"IssuedUtc\")");
                    table.ForeignKey(
                        name: "FK_account_sessions_account_roles_AccountId_Role",
                        columns: x => new { x.AccountId, x.Role },
                        principalSchema: "pertime",
                        principalTable: "account_roles",
                        principalColumns: new[] { "AccountId", "Role" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_relationship_mobile",
                schema: "pertime",
                table: "customer_relationships",
                sql: "\"Mobile\" ~ '^[+]989[0-9]{9}$'");

            migrationBuilder.AddCheckConstraint(
                name: "ck_account_mobile",
                schema: "pertime",
                table: "accounts",
                sql: "\"Mobile\" ~ '^[+]989[0-9]{9}$'");

            migrationBuilder.CreateIndex(
                name: "IX_account_sessions_AccountId_ExpiresUtc",
                schema: "pertime",
                table: "account_sessions",
                columns: new[] { "AccountId", "ExpiresUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_account_sessions_AccountId_Role",
                schema: "pertime",
                table: "account_sessions",
                columns: new[] { "AccountId", "Role" });

            migrationBuilder.CreateIndex(
                name: "IX_account_sessions_TokenDigest",
                schema: "pertime",
                table: "account_sessions",
                column: "TokenDigest",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException("Rollback would remove session data. Use an explicitly approved recovery migration.");
        }
    }
}
