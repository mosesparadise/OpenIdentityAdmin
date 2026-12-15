using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IdentityPlatform.Migrations.PostgreSql.Platform
{
    /// <inheritdoc />
    public partial class ExplicitApplicationConsent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ApplicationConsentPolicy",
                schema: "platform",
                columns: table => new
                {
                    ApplicationId = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: false),
                    Mode = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Revision = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApplicationConsentPolicy", x => x.ApplicationId);
                    table.CheckConstraint("CK_ApplicationConsentPolicy_Explicit", " \"Mode\" = 'explicit' AND RIGHT(\"Mode\", 1) = 't' AND \"Revision\" = 1 ");
                    table.ForeignKey(
                        name: "FK_ApplicationConsentPolicy_ApplicationPolicy_ApplicationId",
                        column: x => x.ApplicationId,
                        principalSchema: "platform",
                        principalTable: "ApplicationPolicy",
                        principalColumn: "ApplicationId",
                        onDelete: ReferentialAction.Restrict);
                });
            migrationBuilder.Sql("""
                LOCK TABLE "platform"."ApplicationPolicy" IN SHARE ROW EXCLUSIVE MODE;
                INSERT INTO "platform"."ApplicationConsentPolicy" ("ApplicationId", "Mode", "Revision")
                SELECT "ApplicationId", 'explicit', 1 FROM "platform"."ApplicationPolicy"
                WHERE "Profile" COLLATE "C" IN ('managed-web-v1', 'managed-web-key-v1');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                LOCK TABLE "platform"."ApplicationPolicy", "platform"."ApplicationConsentPolicy" IN SHARE ROW EXCLUSIVE MODE;
                DO $$
                BEGIN
                    IF EXISTS (SELECT "ApplicationId" FROM "platform"."ApplicationPolicy"
                        WHERE "Profile" COLLATE "C" IN ('managed-web-v1', 'managed-web-key-v1')
                        EXCEPT SELECT "ApplicationId" FROM "platform"."ApplicationConsentPolicy") THEN
                        RAISE EXCEPTION 'Missing application consent policy prevents downgrade';
                    END IF;
                END $$;
                """);
            migrationBuilder.DropTable(
                name: "ApplicationConsentPolicy",
                schema: "platform");
        }
    }
}
