using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PerTime.Operations.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class VerifiedPaymentIntents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "VerifiedPaymentIntentId",
                schema: "pertime",
                table: "business_subscriptions",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "payment_intents",
                schema: "pertime",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BusinessId = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnerAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    RequestId = table.Column<Guid>(type: "uuid", nullable: false),
                    Purpose = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Gateway = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Authority = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    VerifiedReference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    AmountRial = table.Column<long>(type: "bigint", nullable: false),
                    PlanId = table.Column<Guid>(type: "uuid", nullable: true),
                    PlanName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    DurationDays = table.Column<int>(type: "integer", nullable: true),
                    State = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    CreatedUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    SettledUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_payment_intents", x => x.Id);
                    table.UniqueConstraint("AK_payment_intents_BusinessId_Id", x => new { x.BusinessId, x.Id });
                    table.CheckConstraint("ck_payment_intent_amount", "\"AmountRial\" > 0");
                    table.CheckConstraint("ck_payment_intent_purpose", "(\"Purpose\" = 'wallet' AND \"PlanId\" IS NULL AND \"PlanName\" IS NULL AND \"DurationDays\" IS NULL) OR (\"Purpose\" = 'subscription' AND \"PlanId\" IS NOT NULL AND \"PlanName\" IS NOT NULL AND \"DurationDays\" IS NOT NULL AND \"DurationDays\" BETWEEN 1 AND 3650)");
                    table.CheckConstraint("ck_payment_intent_state", "(\"State\" = 'created' AND \"Authority\" IS NULL AND \"VerifiedReference\" IS NULL AND \"SettledUtc\" IS NULL) OR (\"State\" = 'bound' AND \"Authority\" IS NOT NULL AND \"VerifiedReference\" IS NULL AND \"SettledUtc\" IS NULL) OR (\"State\" = 'settled' AND \"Authority\" IS NOT NULL AND \"VerifiedReference\" IS NOT NULL AND \"SettledUtc\" IS NOT NULL AND \"SettledUtc\" >= \"CreatedUtc\")");
                    table.ForeignKey(
                        name: "FK_payment_intents_accounts_OwnerAccountId",
                        column: x => x.OwnerAccountId,
                        principalSchema: "pertime",
                        principalTable: "accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_payment_intents_businesses_BusinessId",
                        column: x => x.BusinessId,
                        principalSchema: "pertime",
                        principalTable: "businesses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_payment_intents_subscription_plans_PlanId",
                        column: x => x.PlanId,
                        principalSchema: "pertime",
                        principalTable: "subscription_plans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_business_subscriptions_BusinessId_VerifiedPaymentIntentId",
                schema: "pertime",
                table: "business_subscriptions",
                columns: new[] { "BusinessId", "VerifiedPaymentIntentId" });

            migrationBuilder.CreateIndex(
                name: "IX_business_subscriptions_VerifiedPaymentIntentId",
                schema: "pertime",
                table: "business_subscriptions",
                column: "VerifiedPaymentIntentId",
                unique: true,
                filter: "\"VerifiedPaymentIntentId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_payment_intents_BusinessId_RequestId",
                schema: "pertime",
                table: "payment_intents",
                columns: new[] { "BusinessId", "RequestId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_payment_intents_Gateway_Authority",
                schema: "pertime",
                table: "payment_intents",
                columns: new[] { "Gateway", "Authority" },
                unique: true,
                filter: "\"Authority\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_payment_intents_Gateway_VerifiedReference",
                schema: "pertime",
                table: "payment_intents",
                columns: new[] { "Gateway", "VerifiedReference" },
                unique: true,
                filter: "\"VerifiedReference\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_payment_intents_OwnerAccountId",
                schema: "pertime",
                table: "payment_intents",
                column: "OwnerAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_payment_intents_PlanId",
                schema: "pertime",
                table: "payment_intents",
                column: "PlanId");

            migrationBuilder.AddForeignKey(
                name: "FK_business_subscriptions_payment_intents_BusinessId_VerifiedP~",
                schema: "pertime",
                table: "business_subscriptions",
                columns: new[] { "BusinessId", "VerifiedPaymentIntentId" },
                principalSchema: "pertime",
                principalTable: "payment_intents",
                principalColumns: new[] { "BusinessId", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new System.NotSupportedException("Destructive rollback requires explicit approval.");
        }
    }
}
