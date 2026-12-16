using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IdentityPlatform.Migrations.SqlServer.Platform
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
                    Subject = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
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
                IF EXISTS (SELECT 1 FROM [platform].[ConsentSuspension] WITH (UPDLOCK, HOLDLOCK))
                    OR EXISTS (SELECT 1 FROM [platform].[ApplicationConsentAudit] WITH (UPDLOCK, HOLDLOCK))
                    OR EXISTS (SELECT 1 FROM [platform].[ApplicationConsentPolicy] WITH (UPDLOCK, HOLDLOCK) WHERE [Revision] <> 1 OR [Decision] IS NOT NULL)
                    THROW 51000, 'Consent decision history prevents downgrade', 1;
                IF EXISTS (SELECT [ApplicationId], DATALENGTH([ApplicationId]) FROM [platform].[ApplicationPolicy] WITH (UPDLOCK, HOLDLOCK)
                    WHERE [Profile] IN (N'managed-web-v1', N'managed-web-key-v1') AND RIGHT([Profile], 1) = N'1'
                    EXCEPT SELECT [ApplicationId], DATALENGTH([ApplicationId]) FROM [platform].[ApplicationConsentPolicy] WITH (UPDLOCK, HOLDLOCK))
                    THROW 51000, 'Missing application consent policy prevents downgrade', 1;
                """);
            migrationBuilder.DropTable(
                name: "ConsentSuspension",
                schema: "platform");
        }
    }
}
