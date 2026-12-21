using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PerTime.Operations.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class IsolatedSandboxGateway : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_payment_intent_state",
                schema: "pertime",
                table: "payment_intents");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "FailedUtc",
                schema: "pertime",
                table: "payment_intents",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "sandbox_gateway_transactions",
                schema: "pertime",
                columns: table => new
                {
                    PaymentIntentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Authority = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Reference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    AmountRial = table.Column<long>(type: "bigint", nullable: false),
                    State = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    CreatedUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    DecidedUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_sandbox_gateway_transactions", x => x.PaymentIntentId);
                    table.CheckConstraint("ck_sandbox_amount", "\"AmountRial\" > 0");
                    table.CheckConstraint("ck_sandbox_state", "(\"State\"='pending' AND \"Reference\" IS NULL AND \"DecidedUtc\" IS NULL) OR (\"State\"='paid' AND \"Reference\" IS NOT NULL AND \"DecidedUtc\" IS NOT NULL AND \"DecidedUtc\">=\"CreatedUtc\") OR (\"State\"='failed' AND \"Reference\" IS NULL AND \"DecidedUtc\" IS NOT NULL AND \"DecidedUtc\">=\"CreatedUtc\")");
                    table.ForeignKey(
                        name: "FK_sandbox_gateway_transactions_payment_intents_PaymentIntentId",
                        column: x => x.PaymentIntentId,
                        principalSchema: "pertime",
                        principalTable: "payment_intents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_payment_intent_state",
                schema: "pertime",
                table: "payment_intents",
                sql: "(\"State\" = 'created' AND \"Authority\" IS NULL AND \"VerifiedReference\" IS NULL AND \"SettledUtc\" IS NULL AND \"FailedUtc\" IS NULL) OR (\"State\" = 'bound' AND \"Authority\" IS NOT NULL AND \"VerifiedReference\" IS NULL AND \"SettledUtc\" IS NULL AND \"FailedUtc\" IS NULL) OR (\"State\" = 'settled' AND \"Authority\" IS NOT NULL AND \"VerifiedReference\" IS NOT NULL AND \"SettledUtc\" IS NOT NULL AND \"SettledUtc\" >= \"CreatedUtc\" AND \"FailedUtc\" IS NULL) OR (\"State\" = 'failed' AND \"Authority\" IS NOT NULL AND \"VerifiedReference\" IS NULL AND \"SettledUtc\" IS NULL AND \"FailedUtc\" IS NOT NULL AND \"FailedUtc\" >= \"CreatedUtc\")");

            migrationBuilder.CreateIndex(
                name: "IX_sandbox_gateway_transactions_Authority",
                schema: "pertime",
                table: "sandbox_gateway_transactions",
                column: "Authority",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_sandbox_gateway_transactions_Reference",
                schema: "pertime",
                table: "sandbox_gateway_transactions",
                column: "Reference",
                unique: true,
                filter: "\"Reference\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new System.NotSupportedException("Destructive rollback requires explicit approval.");
        }
    }
}
