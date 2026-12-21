using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PerTime.Operations.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class ConsentAuditAndRejectedState : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_relationship_consent",
                schema: "pertime",
                table: "customer_relationships");

            migrationBuilder.CreateTable(
                name: "consent_events",
                schema: "pertime",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BusinessId = table.Column<Guid>(type: "uuid", nullable: false),
                    CustomerRelationshipId = table.Column<Guid>(type: "uuid", nullable: false),
                    ActorAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    State = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    CreatedUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_consent_events", x => x.Id);
                    table.CheckConstraint("ck_consent_event_state", "\"State\" IN ('pending','granted','rejected','revoked')");
                    table.ForeignKey(
                        name: "FK_consent_events_accounts_ActorAccountId",
                        column: x => x.ActorAccountId,
                        principalSchema: "pertime",
                        principalTable: "accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_consent_events_customer_relationships_BusinessId_CustomerRe~",
                        columns: x => new { x.BusinessId, x.CustomerRelationshipId },
                        principalSchema: "pertime",
                        principalTable: "customer_relationships",
                        principalColumns: new[] { "BusinessId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_relationship_consent",
                schema: "pertime",
                table: "customer_relationships",
                sql: "\"ConsentState\" IN ('pending','granted','revoked','rejected') AND (\"ConsentState\" <> 'granted' OR (\"CustomerAccountId\" IS NOT NULL AND \"ConsentedUtc\" IS NOT NULL))");

            migrationBuilder.CreateIndex(
                name: "IX_consent_events_ActorAccountId",
                schema: "pertime",
                table: "consent_events",
                column: "ActorAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_consent_events_BusinessId_CustomerRelationshipId",
                schema: "pertime",
                table: "consent_events",
                columns: new[] { "BusinessId", "CustomerRelationshipId" });

            migrationBuilder.CreateIndex(
                name: "IX_consent_events_CustomerRelationshipId_CreatedUtc",
                schema: "pertime",
                table: "consent_events",
                columns: new[] { "CustomerRelationshipId", "CreatedUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new System.NotSupportedException("Destructive rollback requires explicit approval.");
        }
    }
}
