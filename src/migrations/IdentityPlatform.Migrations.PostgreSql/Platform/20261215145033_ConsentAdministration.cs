using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IdentityPlatform.Migrations.PostgreSql.Platform
{
    /// <inheritdoc />
    public partial class ConsentAdministration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ApplicationConsentPolicy_Explicit",
                schema: "platform",
                table: "ApplicationConsentPolicy");

            migrationBuilder.AddColumn<string>(
                name: "Decision",
                schema: "platform",
                table: "ApplicationConsentPolicy",
                type: "character varying(65536)",
                maxLength: 65536,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ApplicationConsentAudit",
                schema: "platform",
                columns: table => new
                {
                    AuditId = table.Column<Guid>(type: "uuid", nullable: false),
                    Revision = table.Column<long>(type: "bigint", nullable: false),
                    Reason = table.Column<int>(type: "integer", nullable: false),
                    Digest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApplicationConsentAudit", x => x.AuditId);
                    table.ForeignKey(
                        name: "FK_ApplicationConsentAudit_SecurityAuditIntent_AuditId",
                        column: x => x.AuditId,
                        principalSchema: "platform",
                        principalTable: "SecurityAuditIntent",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_ApplicationConsentPolicy_Decision",
                schema: "platform",
                table: "ApplicationConsentPolicy",
                sql: "(\"Mode\" = 'explicit' AND RIGHT(\"Mode\", 1) = 't' AND \"Revision\" = 1 AND \"Decision\" IS NULL)\nOR (\"Revision\" > 1 AND \"Decision\" IS NOT NULL AND\n    ((\"Mode\" = 'explicit' AND RIGHT(\"Mode\", 1) = 't') OR (\"Mode\" = 'first-party' AND RIGHT(\"Mode\", 1) = 'y')\n    OR (\"Mode\" = 'external' AND RIGHT(\"Mode\", 1) = 'l')))");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                LOCK TABLE "platform"."ApplicationPolicy", "platform"."ApplicationConsentPolicy", "platform"."ApplicationConsentAudit" IN SHARE ROW EXCLUSIVE MODE;
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM "platform"."ApplicationConsentAudit") OR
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
                name: "ApplicationConsentAudit",
                schema: "platform");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ApplicationConsentPolicy_Decision",
                schema: "platform",
                table: "ApplicationConsentPolicy");

            migrationBuilder.DropColumn(
                name: "Decision",
                schema: "platform",
                table: "ApplicationConsentPolicy");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ApplicationConsentPolicy_Explicit",
                schema: "platform",
                table: "ApplicationConsentPolicy",
                sql: " \"Mode\" = 'explicit' AND RIGHT(\"Mode\", 1) = 't' AND \"Revision\" = 1 ");
        }
    }
}
