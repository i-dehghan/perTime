using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PerTime.Operations.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class SmsStatusReconciliation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LastStatusCheckUtc",
                schema: "pertime",
                table: "sms_deliveries",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LastStatusCode",
                schema: "pertime",
                table: "sms_deliveries",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_sms_deliveries_State_CreatedUtc_LastStatusCheckUtc",
                schema: "pertime",
                table: "sms_deliveries",
                columns: new[] { "State", "CreatedUtc", "LastStatusCheckUtc" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_sms_status_observation",
                schema: "pertime",
                table: "sms_deliveries",
                sql: "(\"LastStatusCode\" IS NULL OR (\"LastStatusCheckUtc\" IS NOT NULL AND \"LastStatusCode\" BETWEEN 0 AND 1000)) AND (\"LastStatusCheckUtc\" IS NULL OR \"LastStatusCheckUtc\" >= \"CreatedUtc\")");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new System.NotSupportedException("Destructive rollback requires explicit approval.");
        }
    }
}
