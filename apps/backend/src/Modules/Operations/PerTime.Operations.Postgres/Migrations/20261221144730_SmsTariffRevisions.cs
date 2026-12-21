using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace PerTime.Operations.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class SmsTariffRevisions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "TariffRevisionId",
                schema: "pertime",
                table: "sms_deliveries",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "sms_tariff_revisions",
                schema: "pertime",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AmountRial = table.Column<long>(type: "bigint", nullable: false),
                    UpdatedByAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_sms_tariff_revisions", x => x.Id);
                    table.UniqueConstraint("AK_sms_tariff_revisions_Id_AmountRial", x => new { x.Id, x.AmountRial });
                    table.CheckConstraint("ck_sms_tariff_positive", "\"AmountRial\" > 0");
                    table.ForeignKey(
                        name: "FK_sms_tariff_revisions_accounts_UpdatedByAccountId",
                        column: x => x.UpdatedByAccountId,
                        principalSchema: "pertime",
                        principalTable: "accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_sms_deliveries_TariffRevisionId_ChargeRial",
                schema: "pertime",
                table: "sms_deliveries",
                columns: new[] { "TariffRevisionId", "ChargeRial" });

            migrationBuilder.CreateIndex(
                name: "IX_sms_tariff_revisions_UpdatedByAccountId",
                schema: "pertime",
                table: "sms_tariff_revisions",
                column: "UpdatedByAccountId");

            migrationBuilder.AddForeignKey(
                name: "FK_sms_deliveries_sms_tariff_revisions_TariffRevisionId_Charge~",
                schema: "pertime",
                table: "sms_deliveries",
                columns: new[] { "TariffRevisionId", "ChargeRial" },
                principalSchema: "pertime",
                principalTable: "sms_tariff_revisions",
                principalColumns: new[] { "Id", "AmountRial" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new System.NotSupportedException("Destructive rollback requires explicit approval.");
        }
    }
}
