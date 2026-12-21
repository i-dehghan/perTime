using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PerTime.Operations.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class BusinessSubscriptions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "subscription_plans",
                schema: "pertime",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    DurationDays = table.Column<int>(type: "integer", nullable: false),
                    PriceRial = table.Column<long>(type: "bigint", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_subscription_plans", x => x.Id);
                    table.CheckConstraint("ck_plan_dates", "\"UpdatedUtc\" >= \"CreatedUtc\"");
                    table.CheckConstraint("ck_plan_duration", "\"DurationDays\" BETWEEN 1 AND 3650");
                    table.CheckConstraint("ck_plan_price", "\"PriceRial\" >= 0");
                });

            migrationBuilder.CreateTable(
                name: "business_subscriptions",
                schema: "pertime",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BusinessId = table.Column<Guid>(type: "uuid", nullable: false),
                    PlanId = table.Column<Guid>(type: "uuid", nullable: false),
                    PlanName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    DurationDays = table.Column<int>(type: "integer", nullable: false),
                    PriceRial = table.Column<long>(type: "bigint", nullable: false),
                    StartsUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    EndsUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    GrantedByAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    RequestId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_business_subscriptions", x => x.Id);
                    table.CheckConstraint("ck_subscription_dates", "\"EndsUtc\" > \"StartsUtc\" AND \"StartsUtc\" >= \"CreatedUtc\"");
                    table.CheckConstraint("ck_subscription_duration", "\"DurationDays\" BETWEEN 1 AND 3650");
                    table.CheckConstraint("ck_subscription_price", "\"PriceRial\" >= 0");
                    table.ForeignKey(
                        name: "FK_business_subscriptions_accounts_GrantedByAccountId",
                        column: x => x.GrantedByAccountId,
                        principalSchema: "pertime",
                        principalTable: "accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_business_subscriptions_businesses_BusinessId",
                        column: x => x.BusinessId,
                        principalSchema: "pertime",
                        principalTable: "businesses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_business_subscriptions_subscription_plans_PlanId",
                        column: x => x.PlanId,
                        principalSchema: "pertime",
                        principalTable: "subscription_plans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_business_subscriptions_BusinessId_EndsUtc",
                schema: "pertime",
                table: "business_subscriptions",
                columns: new[] { "BusinessId", "EndsUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_business_subscriptions_BusinessId_RequestId",
                schema: "pertime",
                table: "business_subscriptions",
                columns: new[] { "BusinessId", "RequestId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_business_subscriptions_GrantedByAccountId",
                schema: "pertime",
                table: "business_subscriptions",
                column: "GrantedByAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_business_subscriptions_PlanId",
                schema: "pertime",
                table: "business_subscriptions",
                column: "PlanId");

            migrationBuilder.CreateIndex(
                name: "IX_subscription_plans_Name",
                schema: "pertime",
                table: "subscription_plans",
                column: "Name",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new System.NotSupportedException("Destructive rollback requires explicit approval.");
        }
    }
}
