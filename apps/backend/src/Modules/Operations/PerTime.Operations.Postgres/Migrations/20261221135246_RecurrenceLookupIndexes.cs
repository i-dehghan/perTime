using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PerTime.Operations.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class RecurrenceLookupIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "ix_visits_latest_lookup",
                schema: "pertime",
                table: "visits",
                columns: new[] { "BusinessId", "CustomerRelationshipId", "BusinessServiceId", "VisitedOn", "CreatedUtc", "Id" },
                descending: new[] { false, false, false, true, true, true });

            migrationBuilder.CreateIndex(
                name: "ix_visits_worker_cursor",
                schema: "pertime",
                table: "visits",
                columns: new[] { "ProviderDue", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_visits_latest_lookup",
                schema: "pertime",
                table: "visits");

            migrationBuilder.DropIndex(
                name: "ix_visits_worker_cursor",
                schema: "pertime",
                table: "visits");
        }
    }
}
