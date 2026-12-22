using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PerTime.Operations.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class ProviderServiceFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddUniqueConstraint(
                name: "AK_visits_BusinessServiceId_Id",
                schema: "pertime",
                table: "visits",
                columns: new[] { "BusinessServiceId", "Id" });

            migrationBuilder.CreateTable(
                name: "service_field_definitions",
                schema: "pertime",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BusinessServiceId = table.Column<Guid>(type: "uuid", nullable: false),
                    Label = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Type = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    OptionsJson = table.Column<string>(type: "jsonb", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_service_field_definitions", x => x.Id);
                    table.UniqueConstraint("AK_service_field_definitions_BusinessServiceId_Id", x => new { x.BusinessServiceId, x.Id });
                    table.CheckConstraint("ck_service_field_options", "jsonb_typeof(\"OptionsJson\") = 'array'");
                    table.CheckConstraint("ck_service_field_type", "\"Type\" IN ('text','number','select')");
                    table.ForeignKey(
                        name: "FK_service_field_definitions_business_services_BusinessService~",
                        column: x => x.BusinessServiceId,
                        principalSchema: "pertime",
                        principalTable: "business_services",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "service_visit_field_values",
                schema: "pertime",
                columns: table => new
                {
                    VisitId = table.Column<Guid>(type: "uuid", nullable: false),
                    DefinitionId = table.Column<Guid>(type: "uuid", nullable: false),
                    BusinessServiceId = table.Column<Guid>(type: "uuid", nullable: false),
                    Label = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Type = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    OptionsJson = table.Column<string>(type: "jsonb", nullable: false),
                    Value = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_service_visit_field_values", x => new { x.VisitId, x.DefinitionId });
                    table.CheckConstraint("ck_service_snapshot_options", "jsonb_typeof(\"OptionsJson\") = 'array'");
                    table.ForeignKey(
                        name: "FK_service_visit_field_values_service_field_definitions_Busine~",
                        columns: x => new { x.BusinessServiceId, x.DefinitionId },
                        principalSchema: "pertime",
                        principalTable: "service_field_definitions",
                        principalColumns: new[] { "BusinessServiceId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_service_visit_field_values_visits_BusinessServiceId_VisitId",
                        columns: x => new { x.BusinessServiceId, x.VisitId },
                        principalSchema: "pertime",
                        principalTable: "visits",
                        principalColumns: new[] { "BusinessServiceId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_service_field_definitions_BusinessServiceId_Label",
                schema: "pertime",
                table: "service_field_definitions",
                columns: new[] { "BusinessServiceId", "Label" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_service_visit_field_values_BusinessServiceId_DefinitionId",
                schema: "pertime",
                table: "service_visit_field_values",
                columns: new[] { "BusinessServiceId", "DefinitionId" });

            migrationBuilder.CreateIndex(
                name: "IX_service_visit_field_values_BusinessServiceId_VisitId",
                schema: "pertime",
                table: "service_visit_field_values",
                columns: new[] { "BusinessServiceId", "VisitId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "service_visit_field_values",
                schema: "pertime");

            migrationBuilder.DropTable(
                name: "service_field_definitions",
                schema: "pertime");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_visits_BusinessServiceId_Id",
                schema: "pertime",
                table: "visits");
        }
    }
}
