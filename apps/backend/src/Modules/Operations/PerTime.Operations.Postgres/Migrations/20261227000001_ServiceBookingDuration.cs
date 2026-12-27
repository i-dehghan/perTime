using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PerTime.Operations.Postgres.Migrations;

public partial class ServiceBookingDuration : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(name: "DurationMinutes", schema: "pertime", table: "business_services", type: "integer", nullable: true);
        migrationBuilder.AddCheckConstraint(name: "ck_service_booking_duration", schema: "pertime", table: "business_services", sql: "\"DurationMinutes\" IS NULL OR \"DurationMinutes\" BETWEEN 5 AND 240");
    }
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(name: "ck_service_booking_duration", schema: "pertime", table: "business_services");
        migrationBuilder.DropColumn(name: "DurationMinutes", schema: "pertime", table: "business_services");
    }
}
