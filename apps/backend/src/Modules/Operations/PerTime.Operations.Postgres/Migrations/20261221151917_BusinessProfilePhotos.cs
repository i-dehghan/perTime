using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PerTime.Operations.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class BusinessProfilePhotos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "business_photos",
                schema: "pertime",
                columns: table => new
                {
                    BusinessId = table.Column<Guid>(type: "uuid", nullable: false),
                    Jpeg = table.Column<byte[]>(type: "bytea", nullable: false),
                    UpdatedUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_business_photos", x => x.BusinessId);
                    table.CheckConstraint("ck_business_photo_bytes", "octet_length(\"Jpeg\") BETWEEN 3 AND 1048576");
                    table.ForeignKey(
                        name: "FK_business_photos_businesses_BusinessId",
                        column: x => x.BusinessId,
                        principalSchema: "pertime",
                        principalTable: "businesses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new System.NotSupportedException("Destructive rollback requires explicit approval.");
        }
    }
}
