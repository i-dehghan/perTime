using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PerTime.Operations.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class PlatformReminderDefaults : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "platform_settings",
                schema: "pertime",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false),
                    DefaultReminderLeadDays = table.Column<int>(type: "integer", nullable: false),
                    UpdatedByAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    UpdatedUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_platform_settings", x => x.Id);
                    table.CheckConstraint("ck_platform_settings", "\"Id\" = 1 AND \"DefaultReminderLeadDays\" BETWEEN 1 AND 30");
                    table.ForeignKey(
                        name: "FK_platform_settings_accounts_UpdatedByAccountId",
                        column: x => x.UpdatedByAccountId,
                        principalSchema: "pertime",
                        principalTable: "accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_platform_settings_UpdatedByAccountId",
                schema: "pertime",
                table: "platform_settings",
                column: "UpdatedByAccountId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new System.NotSupportedException("Destructive rollback requires explicit approval.");
        }
    }
}
