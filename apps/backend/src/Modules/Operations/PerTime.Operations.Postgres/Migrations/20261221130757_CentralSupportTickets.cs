using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PerTime.Operations.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class CentralSupportTickets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "support_tickets",
                schema: "pertime",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RequesterAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    RequesterRole = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    BusinessId = table.Column<Guid>(type: "uuid", nullable: true),
                    RequestId = table.Column<Guid>(type: "uuid", nullable: false),
                    Subject = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CreatedUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_support_tickets", x => x.Id);
                    table.CheckConstraint("ck_support_ticket_dates", "\"UpdatedUtc\" >= \"CreatedUtc\"");
                    table.CheckConstraint("ck_support_ticket_role", "\"RequesterRole\" IN ('customer','provider')");
                    table.CheckConstraint("ck_support_ticket_status", "\"Status\" IN ('open','in_progress','resolved','closed')");
                    table.ForeignKey(
                        name: "FK_support_tickets_account_roles_RequesterAccountId_RequesterR~",
                        columns: x => new { x.RequesterAccountId, x.RequesterRole },
                        principalSchema: "pertime",
                        principalTable: "account_roles",
                        principalColumns: new[] { "AccountId", "Role" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_support_tickets_businesses_BusinessId",
                        column: x => x.BusinessId,
                        principalSchema: "pertime",
                        principalTable: "businesses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "support_messages",
                schema: "pertime",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TicketId = table.Column<Guid>(type: "uuid", nullable: false),
                    ActorAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    ActorRole = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    RequestId = table.Column<Guid>(type: "uuid", nullable: false),
                    Body = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    CreatedUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_support_messages", x => x.Id);
                    table.CheckConstraint("ck_support_message_role", "\"ActorRole\" IN ('customer','provider','admin')");
                    table.ForeignKey(
                        name: "FK_support_messages_account_roles_ActorAccountId_ActorRole",
                        columns: x => new { x.ActorAccountId, x.ActorRole },
                        principalSchema: "pertime",
                        principalTable: "account_roles",
                        principalColumns: new[] { "AccountId", "Role" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_support_messages_support_tickets_TicketId",
                        column: x => x.TicketId,
                        principalSchema: "pertime",
                        principalTable: "support_tickets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_support_messages_ActorAccountId_ActorRole",
                schema: "pertime",
                table: "support_messages",
                columns: new[] { "ActorAccountId", "ActorRole" });

            migrationBuilder.CreateIndex(
                name: "IX_support_messages_TicketId_CreatedUtc",
                schema: "pertime",
                table: "support_messages",
                columns: new[] { "TicketId", "CreatedUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_support_messages_TicketId_RequestId",
                schema: "pertime",
                table: "support_messages",
                columns: new[] { "TicketId", "RequestId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_support_tickets_BusinessId",
                schema: "pertime",
                table: "support_tickets",
                column: "BusinessId");

            migrationBuilder.CreateIndex(
                name: "IX_support_tickets_RequesterAccountId_RequesterRole_RequestId",
                schema: "pertime",
                table: "support_tickets",
                columns: new[] { "RequesterAccountId", "RequesterRole", "RequestId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_support_tickets_Status_UpdatedUtc",
                schema: "pertime",
                table: "support_tickets",
                columns: new[] { "Status", "UpdatedUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new System.NotSupportedException("Destructive rollback requires explicit approval.");
        }
    }
}
