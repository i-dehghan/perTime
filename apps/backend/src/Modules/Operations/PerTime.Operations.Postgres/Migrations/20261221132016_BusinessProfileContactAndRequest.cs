using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PerTime.Operations.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class BusinessProfileContactAndRequest : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_businesses_OwnerAccountId",
                schema: "pertime",
                table: "businesses");

            migrationBuilder.AddColumn<string>(
                name: "ContactFirstName",
                schema: "pertime",
                table: "businesses",
                type: "character varying(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ContactLastName",
                schema: "pertime",
                table: "businesses",
                type: "character varying(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "CreationRequestId",
                schema: "pertime",
                table: "businesses",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_businesses_OwnerAccountId_CreationRequestId",
                schema: "pertime",
                table: "businesses",
                columns: new[] { "OwnerAccountId", "CreationRequestId" },
                unique: true,
                filter: "\"CreationRequestId\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new System.NotSupportedException("Destructive rollback requires explicit approval.");
        }
    }
}
