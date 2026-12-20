using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IdentityPlatform.Migrations.SqlServer.Platform
{
    /// <inheritdoc />
    public partial class ConfigurationFindings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ConfigurationIssue",
                schema: "platform",
                columns: table => new
                {
                    ApplicationId = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Rule = table.Column<int>(type: "int", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    FirstSeenAt = table.Column<long>(type: "bigint", nullable: false),
                    OpenedAt = table.Column<long>(type: "bigint", nullable: false),
                    LastSeenAt = table.Column<long>(type: "bigint", nullable: false),
                    ResolvedAt = table.Column<long>(type: "bigint", nullable: true),
                    Occurrences = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConfigurationIssue", x => new { x.ApplicationId, x.Rule });
                    table.CheckConstraint("CK_ConfigurationIssue_State", "[Rule] BETWEEN 1 AND 5 AND [Version] = 1 AND [Occurrences] > 0 AND\n[FirstSeenAt] >= 0 AND [OpenedAt] >= [FirstSeenAt] AND [LastSeenAt] >= [OpenedAt] AND\n([ResolvedAt] IS NULL OR [ResolvedAt] >= [LastSeenAt])");
                });

            migrationBuilder.CreateTable(
                name: "ConfigurationJob",
                schema: "platform",
                columns: table => new
                {
                    ApplicationId = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Revision = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Attempts = table.Column<int>(type: "int", nullable: false),
                    ClaimedAt = table.Column<long>(type: "bigint", nullable: false),
                    DueAt = table.Column<long>(type: "bigint", nullable: false),
                    CompletedAt = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConfigurationJob", x => x.ApplicationId);
                    table.CheckConstraint("CK_ConfigurationJob_State", "[Attempts] BETWEEN 0 AND 3 AND [ClaimedAt] >= 0 AND [DueAt] > [ClaimedAt] AND\n([CompletedAt] IS NULL OR [CompletedAt] >= 0 AND [CompletedAt] < [DueAt]) AND\n([Attempts] > 0 OR [CompletedAt] IS NOT NULL)");
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM [platform].[ConfigurationJob] WITH (TABLOCKX, HOLDLOCK))
                    OR EXISTS (SELECT 1 FROM [platform].[ConfigurationIssue] WITH (TABLOCKX, HOLDLOCK))
                    THROW 51000, 'Configuration history prevents downgrade', 1;
                """);
            migrationBuilder.DropTable(
                name: "ConfigurationIssue",
                schema: "platform");

            migrationBuilder.DropTable(
                name: "ConfigurationJob",
                schema: "platform");
        }
    }
}
