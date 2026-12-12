using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace IdentityPlatform.Migrations.PostgreSql.Platform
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
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "ResetCooldown",
                schema: "platform",
                columns: table => new
                {
                    Subject = table.Column<string>(type: "character varying(64)", unicode: false, maxLength: 64, nullable: false),
                    Recipient = table.Column<string>(type: "character varying(64)", unicode: false, maxLength: 64, nullable: false),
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
                LOCK TABLE "platform"."RecoveryRequest", "platform"."ResetCooldown" IN ACCESS EXCLUSIVE MODE;
                DO $guard$
                BEGIN
                    IF EXISTS (SELECT 1 FROM "platform"."ResetCooldown") OR EXISTS (
                        SELECT 1 FROM "platform"."RecoveryRequest" WHERE "SelfService" AND NOT "Consumed"
                        AND "ExpiresAt" > EXTRACT(EPOCH FROM CURRENT_TIMESTAMP)) THEN
                        RAISE EXCEPTION 'Self-service reset work still exists';
                    END IF;
                END $guard$;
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
