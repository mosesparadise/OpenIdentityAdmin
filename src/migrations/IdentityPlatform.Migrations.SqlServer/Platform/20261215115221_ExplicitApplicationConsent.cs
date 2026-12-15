using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IdentityPlatform.Migrations.SqlServer.Platform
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
                    ApplicationId = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Mode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Revision = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApplicationConsentPolicy", x => x.ApplicationId);
                    table.CheckConstraint("CK_ApplicationConsentPolicy_Explicit", " [Mode] = 'explicit' AND RIGHT([Mode], 1) = 't' AND [Revision] = 1 ");
                    table.ForeignKey(
                        name: "FK_ApplicationConsentPolicy_ApplicationPolicy_ApplicationId",
                        column: x => x.ApplicationId,
                        principalSchema: "platform",
                        principalTable: "ApplicationPolicy",
                        principalColumn: "ApplicationId",
                        onDelete: ReferentialAction.Restrict);
                });
            migrationBuilder.Sql("""
                INSERT INTO [platform].[ApplicationConsentPolicy] ([ApplicationId], [Mode], [Revision])
                SELECT [ApplicationId], N'explicit', 1 FROM [platform].[ApplicationPolicy] WITH (UPDLOCK, HOLDLOCK)
                WHERE [Profile] IN (N'managed-web-v1', N'managed-web-key-v1') AND RIGHT([Profile], 1) = N'1';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF EXISTS (SELECT [ApplicationId], DATALENGTH([ApplicationId]) FROM [platform].[ApplicationPolicy] WITH (UPDLOCK, HOLDLOCK)
                    WHERE [Profile] IN (N'managed-web-v1', N'managed-web-key-v1') AND RIGHT([Profile], 1) = N'1'
                    EXCEPT SELECT [ApplicationId], DATALENGTH([ApplicationId]) FROM [platform].[ApplicationConsentPolicy] WITH (UPDLOCK, HOLDLOCK))
                    THROW 51000, 'Missing application consent policy prevents downgrade', 1;
                """);
            migrationBuilder.DropTable(
                name: "ApplicationConsentPolicy",
                schema: "platform");
        }
    }
}
