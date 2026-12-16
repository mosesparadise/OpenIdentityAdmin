using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IdentityPlatform.Migrations.PostgreSql.Platform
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
                    SelectorDigest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ApplicationId = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: false),
                    UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    Proof = table.Column<string>(type: "text", nullable: false),
                    Policy = table.Column<string>(type: "text", nullable: false),
                    CorrelationId = table.Column<Guid>(type: "uuid", nullable: false),
                    PasswordVerifiedAt = table.Column<long>(type: "bigint", nullable: false),
                    AuthenticatedAt = table.Column<long>(type: "bigint", nullable: false),
                    ExpiresAt = table.Column<long>(type: "bigint", nullable: false),
                    ObservedAt = table.Column<long>(type: "bigint", nullable: false),
                    Ceiling = table.Column<string>(type: "text", nullable: false),
                    AuthorizationId = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: true),
                    TokenId = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: true),
                    Revision = table.Column<long>(type: "bigint", nullable: false),
                    Blocked = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OfflineSession", x => x.SelectorDigest);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_ApplicationOfflinePolicy_Decision",
                schema: "platform",
                table: "ApplicationOfflinePolicy",
                sql: "\"Mode\" = 'disabled' AND RIGHT(\"Mode\", 1) = 'd' AND \"Revision\" = 1\nOR \"Mode\" = 'enabled' AND RIGHT(\"Mode\", 1) = 'd' AND \"Revision\" > 1");

            migrationBuilder.CreateIndex(
                name: "IX_OfflineSession_AuthorizationId",
                schema: "platform",
                table: "OfflineSession",
                column: "AuthorizationId",
                unique: true);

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
                LOCK TABLE "platform"."ApplicationPolicy", "platform"."ApplicationOfflinePolicy", "platform"."OfflineSession" IN SHARE ROW EXCLUSIVE MODE;
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM "platform"."OfflineSession") OR EXISTS (SELECT "ApplicationId" FROM "platform"."ApplicationPolicy"
                        WHERE "Profile" COLLATE "C" IN ('managed-web-v1', 'managed-web-key-v1')
                        EXCEPT SELECT "ApplicationId" FROM "platform"."ApplicationOfflinePolicy"
                            WHERE "Mode" COLLATE "C" = 'disabled' AND "Revision" = 1)
                        OR EXISTS (SELECT "ApplicationId" FROM "platform"."ApplicationOfflinePolicy"
                            EXCEPT SELECT "ApplicationId" FROM "platform"."ApplicationPolicy"
                            WHERE "Profile" COLLATE "C" IN ('managed-web-v1', 'managed-web-key-v1')) THEN
                        RAISE EXCEPTION 'Unexpected offline policy state prevents downgrade';
                    END IF;
                END $$;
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
                sql: "\"Mode\" = 'disabled' AND RIGHT(\"Mode\", 1) = 'd' AND \"Revision\" = 1");
        }
    }
}
