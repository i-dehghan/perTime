using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace PerTime.Operations.Postgres.Migrations;

[DbContext(typeof(OperationsDbContext))]
[Migration("20261228143000_CustomerMembershipDirection")]
public sealed class CustomerMembershipDirection : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)=>migrationBuilder.Sql("""
        ALTER TABLE pertime.customer_relationships ADD COLUMN "Direction" varchar(8) NOT NULL DEFAULT 'provider';
        ALTER TABLE pertime.customer_relationships ADD CONSTRAINT ck_relationship_direction CHECK ("Direction" IN ('provider','customer') AND ("Direction" <> 'customer' OR "CustomerAccountId" IS NOT NULL));
        """);
    protected override void Down(MigrationBuilder migrationBuilder)=>throw new NotSupportedException("Preserve membership direction history.");
}
