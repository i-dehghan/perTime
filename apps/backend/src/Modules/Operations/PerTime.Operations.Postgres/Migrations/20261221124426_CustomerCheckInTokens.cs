using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PerTime.Operations.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class CustomerCheckInTokens : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "customer_check_ins",
                schema: "pertime",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BusinessId = table.Column<Guid>(type: "uuid", nullable: false),
                    CustomerRelationshipId = table.Column<Guid>(type: "uuid", nullable: false),
                    CustomerAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    TokenDigest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    IssuedUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ExpiresUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    RevokedUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    RedeemedUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    RedeemedByAccountId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_customer_check_ins", x => x.Id);
                    table.CheckConstraint("ck_check_in_dates", "\"ExpiresUtc\" > \"IssuedUtc\" AND (\"RevokedUtc\" IS NULL OR \"RevokedUtc\" >= \"IssuedUtc\") AND (\"RedeemedUtc\" IS NULL OR (\"RedeemedUtc\" >= \"IssuedUtc\" AND \"RedeemedUtc\" < \"ExpiresUtc\"))");
                    table.CheckConstraint("ck_check_in_redeemed", "(\"RedeemedUtc\" IS NULL) = (\"RedeemedByAccountId\" IS NULL) AND (\"RedeemedUtc\" IS NULL OR \"RevokedUtc\" IS NULL)");
                    table.ForeignKey(
                        name: "FK_customer_check_ins_accounts_CustomerAccountId",
                        column: x => x.CustomerAccountId,
                        principalSchema: "pertime",
                        principalTable: "accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_customer_check_ins_accounts_RedeemedByAccountId",
                        column: x => x.RedeemedByAccountId,
                        principalSchema: "pertime",
                        principalTable: "accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_customer_check_ins_customer_relationships_BusinessId_Custom~",
                        columns: x => new { x.BusinessId, x.CustomerRelationshipId },
                        principalSchema: "pertime",
                        principalTable: "customer_relationships",
                        principalColumns: new[] { "BusinessId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_customer_check_ins_BusinessId_CustomerRelationshipId_Expire~",
                schema: "pertime",
                table: "customer_check_ins",
                columns: new[] { "BusinessId", "CustomerRelationshipId", "ExpiresUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_customer_check_ins_CustomerAccountId",
                schema: "pertime",
                table: "customer_check_ins",
                column: "CustomerAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_customer_check_ins_RedeemedByAccountId",
                schema: "pertime",
                table: "customer_check_ins",
                column: "RedeemedByAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_customer_check_ins_TokenDigest",
                schema: "pertime",
                table: "customer_check_ins",
                column: "TokenDigest",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new System.NotSupportedException("Destructive rollback requires explicit approval.");
        }
    }
}
