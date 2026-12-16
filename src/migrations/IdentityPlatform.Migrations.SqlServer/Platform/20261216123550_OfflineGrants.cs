using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IdentityPlatform.Migrations.SqlServer.Platform
{
    /// <inheritdoc />
    public partial class OfflineGrants : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ApplicationOfflinePolicy_Disabled",
                schema: "platform",
                table: "ApplicationOfflinePolicy");

            migrationBuilder.CreateTable(
                name: "OfflineSession",
                schema: "platform",
                columns: table => new
                {
                    SelectorDigest = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false, collation: "Latin1_General_100_BIN2"),
                    ApplicationId = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false, collation: "Latin1_General_100_BIN2"),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Proof = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Policy = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CorrelationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PasswordVerifiedAt = table.Column<long>(type: "bigint", nullable: false),
                    AuthenticatedAt = table.Column<long>(type: "bigint", nullable: false),
                    ExpiresAt = table.Column<long>(type: "bigint", nullable: false),
                    ObservedAt = table.Column<long>(type: "bigint", nullable: false),
                    Ceiling = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    AuthorizationId = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true, collation: "Latin1_General_100_BIN2"),
                    TokenId = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true, collation: "Latin1_General_100_BIN2"),
                    Revision = table.Column<long>(type: "bigint", nullable: false),
                    Blocked = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OfflineSession", x => x.SelectorDigest);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_ApplicationOfflinePolicy_Decision",
                schema: "platform",
                table: "ApplicationOfflinePolicy",
                sql: "[Mode] = 'disabled' AND RIGHT([Mode], 1) = 'd' AND [Revision] = 1\nOR [Mode] = 'enabled' AND RIGHT([Mode], 1) = 'd' AND [Revision] > 1");

            migrationBuilder.CreateIndex(
                name: "IX_OfflineSession_AuthorizationId",
                schema: "platform",
                table: "OfflineSession",
                column: "AuthorizationId",
                unique: true,
                filter: "[AuthorizationId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_OfflineSession_UserId_ExpiresAt",
                schema: "platform",
                table: "OfflineSession",
                columns: new[] { "UserId", "ExpiresAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM [platform].[OfflineSession] WITH (UPDLOCK, HOLDLOCK)) OR EXISTS (SELECT [ApplicationId], DATALENGTH([ApplicationId]) FROM [platform].[ApplicationPolicy] WITH (UPDLOCK, HOLDLOCK)
                    WHERE [Profile] IN (N'managed-web-v1', N'managed-web-key-v1') AND RIGHT([Profile], 1) = N'1'
                    EXCEPT SELECT [ApplicationId], DATALENGTH([ApplicationId]) FROM [platform].[ApplicationOfflinePolicy] WITH (UPDLOCK, HOLDLOCK)
                        WHERE [Mode] = N'disabled' AND DATALENGTH([Mode]) = DATALENGTH(N'disabled') AND [Revision] = 1)
                    OR EXISTS (SELECT [ApplicationId], DATALENGTH([ApplicationId]) FROM [platform].[ApplicationOfflinePolicy] WITH (UPDLOCK, HOLDLOCK)
                        EXCEPT SELECT [ApplicationId], DATALENGTH([ApplicationId]) FROM [platform].[ApplicationPolicy] WITH (UPDLOCK, HOLDLOCK)
                        WHERE [Profile] IN (N'managed-web-v1', N'managed-web-key-v1') AND RIGHT([Profile], 1) = N'1')
                    THROW 51000, 'Unexpected offline policy state prevents downgrade', 1;
                """);
            migrationBuilder.DropTable(
                name: "OfflineSession",
                schema: "platform");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ApplicationOfflinePolicy_Decision",
                schema: "platform",
                table: "ApplicationOfflinePolicy");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ApplicationOfflinePolicy_Disabled",
                schema: "platform",
                table: "ApplicationOfflinePolicy",
                sql: "[Mode] = 'disabled' AND RIGHT([Mode], 1) = 'd' AND [Revision] = 1");
        }
    }
}
