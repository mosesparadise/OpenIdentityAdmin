using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IdentityPlatform.Migrations.SqlServer.Platform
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
                type: "nvarchar(max)",
                maxLength: 65536,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ApplicationConsentAudit",
                schema: "platform",
                columns: table => new
                {
                    AuditId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Revision = table.Column<long>(type: "bigint", nullable: false),
                    Reason = table.Column<int>(type: "int", nullable: false),
                    Digest = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false)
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
                sql: "([Mode] = 'explicit' AND RIGHT([Mode], 1) = 't' AND [Revision] = 1 AND [Decision] IS NULL)\nOR ([Revision] > 1 AND [Decision] IS NOT NULL AND\n    (([Mode] = 'explicit' AND RIGHT([Mode], 1) = 't') OR ([Mode] = 'first-party' AND RIGHT([Mode], 1) = 'y')\n    OR ([Mode] = 'external' AND RIGHT([Mode], 1) = 'l')))");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM [platform].[ApplicationConsentAudit] WITH (UPDLOCK, HOLDLOCK))
                    OR EXISTS (SELECT 1 FROM [platform].[ApplicationConsentPolicy] WITH (UPDLOCK, HOLDLOCK) WHERE [Revision] <> 1 OR [Decision] IS NOT NULL)
                    THROW 51000, 'Consent decision history prevents downgrade', 1;
                IF EXISTS (SELECT [ApplicationId], DATALENGTH([ApplicationId]) FROM [platform].[ApplicationPolicy] WITH (UPDLOCK, HOLDLOCK)
                    WHERE [Profile] IN (N'managed-web-v1', N'managed-web-key-v1') AND RIGHT([Profile], 1) = N'1'
                    EXCEPT SELECT [ApplicationId], DATALENGTH([ApplicationId]) FROM [platform].[ApplicationConsentPolicy] WITH (UPDLOCK, HOLDLOCK))
                    THROW 51000, 'Missing application consent policy prevents downgrade', 1;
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
                sql: " [Mode] = 'explicit' AND RIGHT([Mode], 1) = 't' AND [Revision] = 1 ");
        }
    }
}
