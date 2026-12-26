using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PerTime.Operations.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class MembershipInvitationQr : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "membership_invitations",
                schema: "pertime",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BusinessId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProviderAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    TokenDigest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    IssuedUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ExpiresUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    RevokedUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    RedeemedUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    RedeemedByAccountId = table.Column<Guid>(type: "uuid", nullable: true),
                    RedeemedRelationshipId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_membership_invitations", x => x.Id);
                    table.CheckConstraint("ck_membership_invite_dates", "\"ExpiresUtc\" = \"IssuedUtc\" + interval '2 minutes' AND (\"RevokedUtc\" IS NULL OR \"RevokedUtc\" >= \"IssuedUtc\") AND (\"RedeemedUtc\" IS NULL OR (\"RedeemedUtc\" >= \"IssuedUtc\" AND \"RedeemedUtc\" < \"ExpiresUtc\"))");
                    table.CheckConstraint("ck_membership_invite_redeemed", "(\"RedeemedUtc\" IS NULL) = (\"RedeemedByAccountId\" IS NULL) AND (\"RedeemedUtc\" IS NULL) = (\"RedeemedRelationshipId\" IS NULL) AND (\"RedeemedUtc\" IS NULL OR \"RevokedUtc\" IS NULL)");
                    table.ForeignKey(
                        name: "FK_membership_invitations_accounts_ProviderAccountId",
                        column: x => x.ProviderAccountId,
                        principalSchema: "pertime",
                        principalTable: "accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_membership_invitations_accounts_RedeemedByAccountId",
                        column: x => x.RedeemedByAccountId,
                        principalSchema: "pertime",
                        principalTable: "accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_membership_invitations_businesses_BusinessId",
                        column: x => x.BusinessId,
                        principalSchema: "pertime",
                        principalTable: "businesses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_membership_invitations_customer_relationships_BusinessId_Re~",
                        columns: x => new { x.BusinessId, x.RedeemedRelationshipId },
                        principalSchema: "pertime",
                        principalTable: "customer_relationships",
                        principalColumns: new[] { "BusinessId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_membership_invitations_BusinessId_ExpiresUtc",
                schema: "pertime",
                table: "membership_invitations",
                columns: new[] { "BusinessId", "ExpiresUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_membership_invitations_BusinessId_RedeemedRelationshipId",
                schema: "pertime",
                table: "membership_invitations",
                columns: new[] { "BusinessId", "RedeemedRelationshipId" });

            migrationBuilder.CreateIndex(
                name: "IX_membership_invitations_ProviderAccountId",
                schema: "pertime",
                table: "membership_invitations",
                column: "ProviderAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_membership_invitations_RedeemedByAccountId",
                schema: "pertime",
                table: "membership_invitations",
                column: "RedeemedByAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_membership_invitations_TokenDigest",
                schema: "pertime",
                table: "membership_invitations",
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
