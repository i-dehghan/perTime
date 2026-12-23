using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PerTime.Operations.Postgres.Migrations;

public partial class BookingSlotDuration : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(name: "BookingSlotMinutes", schema: "pertime", table: "businesses", type: "integer", nullable: false, defaultValue: 60);
        migrationBuilder.AddCheckConstraint(name: "ck_business_slot_minutes", schema: "pertime", table: "businesses", sql: "\"BookingSlotMinutes\" BETWEEN 5 AND 240");
    }
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(name: "ck_business_slot_minutes", schema: "pertime", table: "businesses");
        migrationBuilder.DropColumn(name: "BookingSlotMinutes", schema: "pertime", table: "businesses");
    }
}
