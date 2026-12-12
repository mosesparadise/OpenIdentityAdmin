using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace IdentityPlatform.Migrations.SqlServer.Platform
{
    /// <inheritdoc />
    public partial class SelfServiceReset : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "SelfService",
                schema: "platform",
                table: "RecoveryRequest",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "ResetCooldown",
                schema: "platform",
                columns: table => new
                {
                    Subject = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                    Recipient = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                    ExpiresAt = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ResetCooldown", x => x.Subject);
                });

            migrationBuilder.InsertData(
                schema: "platform",
                table: "RegistrationWindow",
                columns: new[] { "Id", "Attempts", "StartedAt" },
                values: new object[,]
                {
                    { 3, 0, 0L },
                    { 4, 0, 0L }
                });

            migrationBuilder.CreateIndex(
                name: "IX_ResetCooldown_ExpiresAt",
                schema: "platform",
                table: "ResetCooldown",
                column: "ExpiresAt");

            migrationBuilder.CreateIndex(
                name: "IX_ResetCooldown_Recipient",
                schema: "platform",
                table: "ResetCooldown",
                column: "Recipient",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM [platform].[ResetCooldown] WITH (TABLOCKX, HOLDLOCK)) OR EXISTS (
                    SELECT 1 FROM [platform].[RecoveryRequest] WITH (TABLOCKX, HOLDLOCK)
                    WHERE [SelfService] = 1 AND [Consumed] = 0 AND [ExpiresAt] > DATEDIFF_BIG(SECOND, '19700101', SYSUTCDATETIME()))
                    THROW 51000, 'Self-service reset work still exists', 1;
                """);

            migrationBuilder.DropTable(
                name: "ResetCooldown",
                schema: "platform");

            migrationBuilder.DeleteData(
                schema: "platform",
                table: "RegistrationWindow",
                keyColumn: "Id",
                keyValue: 3);

            migrationBuilder.DeleteData(
                schema: "platform",
                table: "RegistrationWindow",
                keyColumn: "Id",
                keyValue: 4);

            migrationBuilder.DropColumn(
                name: "SelfService",
                schema: "platform",
                table: "RecoveryRequest");
        }
    }
}
