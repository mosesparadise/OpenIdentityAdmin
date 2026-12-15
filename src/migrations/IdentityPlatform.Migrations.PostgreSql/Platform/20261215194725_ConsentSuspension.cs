using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IdentityPlatform.Migrations.PostgreSql.Platform
{
    /// <inheritdoc />
    public partial class ConsentSuspension : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ConsentSuspension",
                schema: "platform",
                columns: table => new
                {
                    Subject = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Through = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConsentSuspension", x => x.Subject);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ConsentSuspension_Through",
                schema: "platform",
                table: "ConsentSuspension",
                column: "Through");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                LOCK TABLE "platform"."ApplicationPolicy", "platform"."ApplicationConsentPolicy", "platform"."ApplicationConsentAudit", "platform"."ConsentSuspension" IN SHARE ROW EXCLUSIVE MODE;
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM "platform"."ConsentSuspension") OR
                        EXISTS (SELECT 1 FROM "platform"."ApplicationConsentAudit") OR
                        EXISTS (SELECT 1 FROM "platform"."ApplicationConsentPolicy" WHERE "Revision" <> 1 OR "Decision" IS NOT NULL) THEN
                        RAISE EXCEPTION 'Consent decision history prevents downgrade';
                    END IF;
                    IF EXISTS (SELECT "ApplicationId" FROM "platform"."ApplicationPolicy"
                        WHERE "Profile" COLLATE "C" IN ('managed-web-v1', 'managed-web-key-v1')
                        EXCEPT SELECT "ApplicationId" FROM "platform"."ApplicationConsentPolicy") THEN
                        RAISE EXCEPTION 'Missing application consent policy prevents downgrade';
                    END IF;
                END $$;
                """);
            migrationBuilder.DropTable(
                name: "ConsentSuspension",
                schema: "platform");
        }
    }
}
