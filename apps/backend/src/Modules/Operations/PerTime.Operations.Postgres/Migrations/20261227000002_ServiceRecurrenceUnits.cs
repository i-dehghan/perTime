using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PerTime.Operations.Postgres.Migrations;

public partial class ServiceRecurrenceUnits : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(name: "RecurrenceUnit", schema: "pertime", table: "business_services",
            type: "character varying(8)", nullable: false, defaultValue: "day");
        migrationBuilder.AddCheckConstraint(name: "ck_service_recurrence_unit", schema: "pertime", table: "business_services",
            sql: "(\"RecurrenceUnit\" IN ('day','hour') AND \"IntervalDays\" BETWEEN 1 AND 3650) OR (\"RecurrenceUnit\"='month' AND \"IntervalDays\" BETWEEN 1 AND 120) OR (\"RecurrenceUnit\"='year' AND \"IntervalDays\" BETWEEN 1 AND 10)");
        migrationBuilder.AddColumn<int>(name: "RecurrenceCount", schema: "pertime", table: "visits", type: "integer", nullable: true);
        migrationBuilder.AddColumn<string>(name: "RecurrenceUnit", schema: "pertime", table: "visits",
            type: "character varying(8)", nullable: true);
        foreach (var column in new[] { "VisitedAtUtc", "BaseDueAtUtc", "ProviderDueAtUtc" })
            migrationBuilder.AddColumn<System.DateTimeOffset>(name: column, schema: "pertime", table: "visits",
                type: "timestamp with time zone", nullable: true);
        // Existing calendar-day rows retain the exact former constraint. Only explicit hourly
        // snapshots may have a same-day due date, and then their UTC timestamps must be valid.
        migrationBuilder.DropCheckConstraint(name: "ck_visit_dates", schema: "pertime", table: "visits");
        migrationBuilder.AddCheckConstraint(name: "ck_visit_dates", schema: "pertime", table: "visits", sql: "((\"RecurrenceUnit\"='hour' AND \"RecurrenceUnit\" IS NOT NULL AND \"VisitedAtUtc\" IS NOT NULL AND \"BaseDueAtUtc\" IS NOT NULL AND \"ProviderDueAtUtc\" IS NOT NULL AND \"BaseDueAtUtc\">\"VisitedAtUtc\" AND \"ProviderDueAtUtc\">\"VisitedAtUtc\" AND \"BaseDue\">=\"VisitedOn\" AND \"ProviderDue\">=\"VisitedOn\") OR (\"RecurrenceUnit\" IS DISTINCT FROM 'hour' AND \"VisitedAtUtc\" IS NULL AND \"BaseDueAtUtc\" IS NULL AND \"ProviderDueAtUtc\" IS NULL AND \"BaseDue\">\"VisitedOn\" AND \"ProviderDue\">\"VisitedOn\"))");
        migrationBuilder.AddCheckConstraint(name: "ck_visit_recurrence_snapshot", schema: "pertime", table: "visits", sql: "((\"RecurrenceUnit\" IS NULL AND \"RecurrenceCount\" IS NULL) OR (\"RecurrenceUnit\" IS NOT NULL AND \"RecurrenceCount\" IS NOT NULL AND ((\"RecurrenceUnit\" IN ('day','hour') AND \"RecurrenceCount\" BETWEEN 1 AND 3650) OR (\"RecurrenceUnit\"='month' AND \"RecurrenceCount\" BETWEEN 1 AND 120) OR (\"RecurrenceUnit\"='year' AND \"RecurrenceCount\" BETWEEN 1 AND 10))))");
    }
    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new System.NotSupportedException("Destructive rollback requires explicit approval.");
}
