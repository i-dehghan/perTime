using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PerTime.Operations.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class SmsWalletLedger : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "verified_wallet_payments",
                schema: "pertime",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BusinessId = table.Column<Guid>(type: "uuid", nullable: false),
                    Gateway = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Reference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    AmountRial = table.Column<long>(type: "bigint", nullable: false),
                    VerifiedUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_verified_wallet_payments", x => x.Id);
                    table.UniqueConstraint("AK_verified_wallet_payments_BusinessId_Id", x => new { x.BusinessId, x.Id });
                    table.CheckConstraint("ck_wallet_payment_amount", "\"AmountRial\" > 0");
                    table.ForeignKey(
                        name: "FK_verified_wallet_payments_businesses_BusinessId",
                        column: x => x.BusinessId,
                        principalSchema: "pertime",
                        principalTable: "businesses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "sms_wallet_entries",
                schema: "pertime",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BusinessId = table.Column<Guid>(type: "uuid", nullable: false),
                    Sequence = table.Column<long>(type: "bigint", nullable: false),
                    Kind = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    SourceId = table.Column<Guid>(type: "uuid", nullable: false),
                    VerifiedPaymentId = table.Column<Guid>(type: "uuid", nullable: true),
                    AmountRial = table.Column<long>(type: "bigint", nullable: false),
                    BalanceAfterRial = table.Column<long>(type: "bigint", nullable: false),
                    CreatedUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_sms_wallet_entries", x => x.Id);
                    table.CheckConstraint("ck_wallet_entry_amount", "\"AmountRial\" > 0 AND \"BalanceAfterRial\" >= 0 AND \"Sequence\" > 0");
                    table.CheckConstraint("ck_wallet_entry_kind", "(\"Kind\" = 'credit' AND \"VerifiedPaymentId\" IS NOT NULL AND \"VerifiedPaymentId\" = \"SourceId\") OR (\"Kind\" = 'debit' AND \"VerifiedPaymentId\" IS NULL)");
                    table.ForeignKey(
                        name: "FK_sms_wallet_entries_businesses_BusinessId",
                        column: x => x.BusinessId,
                        principalSchema: "pertime",
                        principalTable: "businesses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_sms_wallet_entries_verified_wallet_payments_BusinessId_Veri~",
                        columns: x => new { x.BusinessId, x.VerifiedPaymentId },
                        principalSchema: "pertime",
                        principalTable: "verified_wallet_payments",
                        principalColumns: new[] { "BusinessId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_sms_wallet_entries_BusinessId_Sequence",
                schema: "pertime",
                table: "sms_wallet_entries",
                columns: new[] { "BusinessId", "Sequence" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_sms_wallet_entries_BusinessId_SourceId",
                schema: "pertime",
                table: "sms_wallet_entries",
                columns: new[] { "BusinessId", "SourceId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_sms_wallet_entries_BusinessId_VerifiedPaymentId",
                schema: "pertime",
                table: "sms_wallet_entries",
                columns: new[] { "BusinessId", "VerifiedPaymentId" });

            migrationBuilder.CreateIndex(
                name: "IX_verified_wallet_payments_Gateway_Reference",
                schema: "pertime",
                table: "verified_wallet_payments",
                columns: new[] { "Gateway", "Reference" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new System.NotSupportedException("Destructive rollback requires explicit approval.");
        }
    }
}
