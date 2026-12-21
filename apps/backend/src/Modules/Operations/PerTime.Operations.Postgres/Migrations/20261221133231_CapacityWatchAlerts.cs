using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PerTime.Operations.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class CapacityWatchAlerts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "capacity_watches",
                schema: "pertime",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BusinessId = table.Column<Guid>(type: "uuid", nullable: false),
                    CustomerRelationshipId = table.Column<Guid>(type: "uuid", nullable: false),
                    CustomerAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    BusinessServiceId = table.Column<Guid>(type: "uuid", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Start = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    End = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    FulfilledUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_capacity_watches", x => x.Id);
                    table.CheckConstraint("ck_capacity_watch_fulfilled", "\"FulfilledUtc\" IS NULL OR (\"FulfilledUtc\" >= \"CreatedUtc\" AND NOT \"IsActive\")");
                    table.CheckConstraint("ck_capacity_watch_time", "\"Start\" < \"End\"");
                    table.ForeignKey(
                        name: "FK_capacity_watches_accounts_CustomerAccountId",
                        column: x => x.CustomerAccountId,
                        principalSchema: "pertime",
                        principalTable: "accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_capacity_watches_business_services_BusinessId_BusinessServi~",
                        columns: x => new { x.BusinessId, x.BusinessServiceId },
                        principalSchema: "pertime",
                        principalTable: "business_services",
                        principalColumns: new[] { "BusinessId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_capacity_watches_customer_relationships_BusinessId_Customer~",
                        columns: x => new { x.BusinessId, x.CustomerRelationshipId },
                        principalSchema: "pertime",
                        principalTable: "customer_relationships",
                        principalColumns: new[] { "BusinessId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_capacity_watches_BusinessId_BusinessServiceId",
                schema: "pertime",
                table: "capacity_watches",
                columns: new[] { "BusinessId", "BusinessServiceId" });

            migrationBuilder.CreateIndex(
                name: "IX_capacity_watches_BusinessId_CustomerRelationshipId",
                schema: "pertime",
                table: "capacity_watches",
                columns: new[] { "BusinessId", "CustomerRelationshipId" });

            migrationBuilder.CreateIndex(
                name: "IX_capacity_watches_CustomerAccountId_BusinessId_BusinessServi~",
                schema: "pertime",
                table: "capacity_watches",
                columns: new[] { "CustomerAccountId", "BusinessId", "BusinessServiceId", "Date", "Start", "End" },
                unique: true,
                filter: "\"IsActive\" AND \"FulfilledUtc\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_capacity_watches_IsActive_Date",
                schema: "pertime",
                table: "capacity_watches",
                columns: new[] { "IsActive", "Date" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new System.NotSupportedException("Destructive rollback requires explicit approval.");
        }
    }
}
