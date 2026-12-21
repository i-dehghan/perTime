using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace PerTime.Operations.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class SmsOutboxAndOptIn : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "SmsEnabled",
                schema: "pertime",
                table: "reminder_preferences",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "sms_deliveries",
                schema: "pertime",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    LocalId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    NotificationId = table.Column<Guid>(type: "uuid", nullable: false),
                    BusinessId = table.Column<Guid>(type: "uuid", nullable: false),
                    RecipientAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    ChargeRial = table.Column<long>(type: "bigint", nullable: false),
                    State = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    ProviderMessageId = table.Column<long>(type: "bigint", nullable: true),
                    CreatedUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CompletedUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_sms_deliveries", x => x.Id);
                    table.CheckConstraint("ck_sms_delivery_charge", "\"ChargeRial\" > 0 AND \"LocalId\" > 0");
                    table.CheckConstraint("ck_sms_delivery_state", "(\"State\" IN ('sending','unknown') AND \"ProviderMessageId\" IS NULL AND \"CompletedUtc\" IS NULL) OR (\"State\" = 'accepted' AND \"ProviderMessageId\" IS NOT NULL AND \"ProviderMessageId\" > 0 AND \"CompletedUtc\" IS NOT NULL AND \"CompletedUtc\" >= \"CreatedUtc\")");
                    table.ForeignKey(
                        name: "FK_sms_deliveries_accounts_RecipientAccountId",
                        column: x => x.RecipientAccountId,
                        principalSchema: "pertime",
                        principalTable: "accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_sms_deliveries_businesses_BusinessId",
                        column: x => x.BusinessId,
                        principalSchema: "pertime",
                        principalTable: "businesses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_sms_deliveries_notifications_NotificationId",
                        column: x => x.NotificationId,
                        principalSchema: "pertime",
                        principalTable: "notifications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_sms_deliveries_BusinessId_State",
                schema: "pertime",
                table: "sms_deliveries",
                columns: new[] { "BusinessId", "State" });

            migrationBuilder.CreateIndex(
                name: "IX_sms_deliveries_LocalId",
                schema: "pertime",
                table: "sms_deliveries",
                column: "LocalId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_sms_deliveries_NotificationId",
                schema: "pertime",
                table: "sms_deliveries",
                column: "NotificationId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_sms_deliveries_ProviderMessageId",
                schema: "pertime",
                table: "sms_deliveries",
                column: "ProviderMessageId",
                unique: true,
                filter: "\"ProviderMessageId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_sms_deliveries_RecipientAccountId",
                schema: "pertime",
                table: "sms_deliveries",
                column: "RecipientAccountId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new System.NotSupportedException("Destructive rollback requires explicit approval.");
        }
    }
}
