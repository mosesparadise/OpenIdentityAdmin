using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IdentityPlatform.Migrations.PostgreSql.Platform
{
    /// <inheritdoc />
    public partial class OrdinaryIssuerSession : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "EndedAt",
                schema: "platform",
                table: "LocalIdentitySession",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "OrdinarySignInWindow",
                schema: "platform",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false),
                    StartedAt = table.Column<long>(type: "bigint", nullable: false),
                    Attempts = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrdinarySignInWindow", x => x.Id);
                });

            migrationBuilder.InsertData(
                schema: "platform",
                table: "OrdinarySignInWindow",
                columns: new[] { "Id", "Attempts", "StartedAt" },
                values: new object[] { 1, 0, 0L });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                LOCK TABLE "platform"."OrdinarySignInWindow", "platform"."LocalIdentitySession" IN ACCESS EXCLUSIVE MODE;
                DO $guard$
                BEGIN
                    IF EXISTS (SELECT 1 FROM "platform"."LocalIdentitySession"
                        WHERE "Id" COLLATE "C" LIKE 'o1.%' OR "EndedAt" IS NOT NULL) THEN
                        RAISE EXCEPTION 'Ordinary issuer session state still exists';
                    END IF;
                END $guard$;
                """);

            migrationBuilder.DropTable(
                name: "OrdinarySignInWindow",
                schema: "platform");

            migrationBuilder.DropColumn(
                name: "EndedAt",
                schema: "platform",
                table: "LocalIdentitySession");
        }
    }
}
