using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PerTime.Operations.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class NullableReminderLeadOverride : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_reminder_preferences",
                schema: "pertime",
                table: "reminder_preferences");

            migrationBuilder.AlterColumn<int>(
                name: "LeadDays",
                schema: "pertime",
                table: "reminder_preferences",
                type: "integer",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "integer");

            migrationBuilder.AddCheckConstraint(
                name: "ck_reminder_preferences",
                schema: "pertime",
                table: "reminder_preferences",
                sql: "\"Weekdays\" BETWEEN 0 AND 127 AND (\"LeadDays\" IS NULL OR \"LeadDays\" BETWEEN 1 AND 30)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new System.NotSupportedException("Destructive rollback requires explicit approval.");
        }
    }
}
