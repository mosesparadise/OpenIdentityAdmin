using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IdentityPlatform.Migrations.PostgreSql.Platform
{
    /// <inheritdoc />
    public partial class OfflineAccessAuthority : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                -- Lock before inspecting bootstrap ownership or changing the authority witnessed by pending reviews.
                LOCK TABLE "platform"."AdministratorGovernance", "platform"."AdministratorBootstrapReceipt",
                    "platform"."AspNetRoles", "platform"."AspNetRoleClaims" IN SHARE ROW EXCLUSIVE MODE;
                DO $$
                DECLARE platform_role text;
                BEGIN
                    IF (SELECT "BootstrapConsumed" FROM "platform"."AdministratorGovernance" WHERE "Id" = 1)
                        IS DISTINCT FROM EXISTS (SELECT 1 FROM "platform"."AdministratorBootstrapReceipt" WHERE "Id" = 1) THEN
                        RAISE EXCEPTION 'Inconsistent administrator bootstrap state';
                    END IF;
                    IF EXISTS (SELECT 1 FROM "platform"."AspNetRoleClaims"
                        WHERE "ClaimType" COLLATE "C" = 'identityplatform.permission' AND "ClaimValue" COLLATE "C" = 'applications.offline') THEN
                        RAISE EXCEPTION 'Unexpected offline permission';
                    END IF;
                    IF NOT EXISTS (SELECT 1 FROM "platform"."AdministratorBootstrapReceipt") THEN RETURN; END IF;
                    SELECT "Id" INTO STRICT platform_role FROM "platform"."AspNetRoles"
                        WHERE "Name" COLLATE "C" = 'PlatformAdministrator' AND "NormalizedName" COLLATE "C" = 'PLATFORMADMINISTRATOR';
                    -- Match the whitespace and case checks in GovernanceGrants before treating a claim as unrelated.
                    IF EXISTS (SELECT 1 FROM "platform"."AspNetRoleClaims" WHERE "RoleId" = platform_role
                        AND lower(btrim("ClaimType", U&'\0009\000A\000B\000C\000D\0020\0085\00A0\1680\2000\2001\2002\2003\2004\2005\2006\2007\2008\2009\200A\2028\2029\202F\205F\3000') COLLATE "C") = 'identityplatform.permission'
                        AND "ClaimType" COLLATE "C" <> 'identityplatform.permission') THEN
                        RAISE EXCEPTION 'Incompatible administrator permission type';
                    END IF;
                    IF (SELECT "BundleVersion" FROM "platform"."AdministratorBootstrapReceipt") NOT IN (1, 2, 3) OR
                       (SELECT count(*) FROM "platform"."AspNetRoleClaims" WHERE "RoleId" = platform_role) >= 128 OR
                       (SELECT count(*) FROM "platform"."AspNetRoleClaims" WHERE "RoleId" = platform_role
                            AND "ClaimType" COLLATE "C" = 'identityplatform.permission') <> 27 OR
                       EXISTS (SELECT required FROM (VALUES
                            ('applications.read'), ('applications.write'), ('applications.credentials'), ('applications.disable'),
                            ('scopes.read'), ('scopes.write'), ('audiences.read'), ('audiences.write'),
                            ('configuration.read'), ('configuration.evaluate'), ('users.read'), ('users.write'),
                            ('users.disable'), ('users.unlock'), ('users.recovery'), ('roles.read'),
                            ('roles.write'), ('roles.permissions'), ('grants.read'), ('grants.revoke'),
                            ('sessions.read'), ('sessions.revoke'), ('audit.read'), ('keys.read'),
                            ('administrators.assign'), ('users.delete'), ('applications.preapprove')
                        ) AS old_bundle(required)
                        EXCEPT SELECT "ClaimValue" COLLATE "C" FROM "platform"."AspNetRoleClaims" WHERE "RoleId" = platform_role
                            AND "ClaimType" COLLATE "C" = 'identityplatform.permission') THEN
                        RAISE EXCEPTION 'Incompatible platform administrator bundle';
                    END IF;
                    INSERT INTO "platform"."AspNetRoleClaims" ("RoleId","ClaimType","ClaimValue")
                        VALUES (platform_role,'identityplatform.permission','applications.offline');
                    UPDATE "platform"."AspNetRoles" SET "ConcurrencyStamp" = gen_random_uuid()::text WHERE "Id" = platform_role;
                    UPDATE "platform"."AdministratorGovernance" SET "AuthorityRevision" = "AuthorityRevision" + 1 WHERE "Id" = 1;
                END $$;
                """);
            migrationBuilder.CreateTable(
                name: "ApplicationOfflinePolicy",
                schema: "platform",
                columns: table => new
                {
                    ApplicationId = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: false),
                    Mode = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Revision = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApplicationOfflinePolicy", x => x.ApplicationId);
                    table.CheckConstraint("CK_ApplicationOfflinePolicy_Disabled", "\"Mode\" = 'disabled' AND RIGHT(\"Mode\", 1) = 'd' AND \"Revision\" = 1");
                    table.ForeignKey(
                        name: "FK_ApplicationOfflinePolicy_ApplicationPolicy_ApplicationId",
                        column: x => x.ApplicationId,
                        principalSchema: "platform",
                        principalTable: "ApplicationPolicy",
                        principalColumn: "ApplicationId",
                        onDelete: ReferentialAction.Restrict);
                });
            migrationBuilder.Sql("""
                LOCK TABLE "platform"."ApplicationPolicy" IN SHARE ROW EXCLUSIVE MODE;
                INSERT INTO "platform"."ApplicationOfflinePolicy" ("ApplicationId", "Mode", "Revision")
                SELECT "ApplicationId", 'disabled', 1 FROM "platform"."ApplicationPolicy"
                WHERE "Profile" COLLATE "C" IN ('managed-web-v1', 'managed-web-key-v1');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                -- Lock before inspecting bootstrap ownership or changing the authority witnessed by pending reviews.
                LOCK TABLE "platform"."AdministratorGovernance", "platform"."AdministratorBootstrapReceipt",
                    "platform"."AspNetRoles", "platform"."AspNetRoleClaims" IN SHARE ROW EXCLUSIVE MODE;
                DO $$
                DECLARE platform_role text; removed bigint;
                BEGIN
                    IF (SELECT "BootstrapConsumed" FROM "platform"."AdministratorGovernance" WHERE "Id" = 1)
                        IS DISTINCT FROM EXISTS (SELECT 1 FROM "platform"."AdministratorBootstrapReceipt" WHERE "Id" = 1) THEN
                        RAISE EXCEPTION 'Inconsistent administrator bootstrap state';
                    END IF;
                    IF NOT EXISTS (SELECT 1 FROM "platform"."AdministratorBootstrapReceipt") THEN RETURN; END IF;
                    IF EXISTS (SELECT 1 FROM "platform"."AdministratorBootstrapReceipt" WHERE "BundleVersion" NOT IN (1, 2, 3)) THEN
                        RAISE EXCEPTION 'A newer bootstrap receipt prevents offline downgrade';
                    END IF;
                    SELECT "Id" INTO STRICT platform_role FROM "platform"."AspNetRoles"
                        WHERE "Name" COLLATE "C" = 'PlatformAdministrator' AND "NormalizedName" COLLATE "C" = 'PLATFORMADMINISTRATOR';
                    DELETE FROM "platform"."AspNetRoleClaims" WHERE "RoleId" = platform_role
                        AND "ClaimType" COLLATE "C" = 'identityplatform.permission' AND "ClaimValue" COLLATE "C" = 'applications.offline';
                    GET DIAGNOSTICS removed = ROW_COUNT;
                    IF removed <> 1 THEN RAISE EXCEPTION 'Missing or duplicate offline permission'; END IF;
                    UPDATE "platform"."AspNetRoles" SET "ConcurrencyStamp" = gen_random_uuid()::text WHERE "Id" = platform_role;
                    UPDATE "platform"."AdministratorGovernance" SET "AuthorityRevision" = "AuthorityRevision" + 1 WHERE "Id" = 1;
                END $$;
                """);
            migrationBuilder.Sql("""
                LOCK TABLE "platform"."ApplicationPolicy", "platform"."ApplicationOfflinePolicy" IN SHARE ROW EXCLUSIVE MODE;
                DO $$
                BEGIN
                    IF EXISTS (SELECT "ApplicationId" FROM "platform"."ApplicationPolicy"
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
                name: "ApplicationOfflinePolicy",
                schema: "platform");
        }
    }
}
