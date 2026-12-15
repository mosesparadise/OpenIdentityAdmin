using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IdentityPlatform.Migrations.PostgreSql.Platform
{
    /// <inheritdoc />
    public partial class ConsentPreapprovalPermission : Migration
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
                        WHERE "ClaimType" COLLATE "C" = 'identityplatform.permission' AND "ClaimValue" COLLATE "C" = 'applications.preapprove') THEN
                        RAISE EXCEPTION 'Unexpected preapproval permission';
                    END IF;
                    IF NOT EXISTS (SELECT 1 FROM "platform"."AdministratorBootstrapReceipt") THEN RETURN; END IF;
                    SELECT "Id" INTO STRICT platform_role FROM "platform"."AspNetRoles"
                        WHERE "Name" COLLATE "C" = 'PlatformAdministrator' AND "NormalizedName" COLLATE "C" = 'PLATFORMADMINISTRATOR';
                    IF (SELECT "BundleVersion" FROM "platform"."AdministratorBootstrapReceipt") NOT IN (1, 2) OR
                       (SELECT count(*) FROM "platform"."AspNetRoleClaims" WHERE "RoleId" = platform_role) >= 128 OR
                       (SELECT count(*) FROM "platform"."AspNetRoleClaims" WHERE "RoleId" = platform_role
                            AND "ClaimType" COLLATE "C" = 'identityplatform.permission') <> 26 OR
                       EXISTS (SELECT required FROM (VALUES
                            ('applications.read'), ('applications.write'), ('applications.credentials'), ('applications.disable'),
                            ('scopes.read'), ('scopes.write'), ('audiences.read'), ('audiences.write'),
                            ('configuration.read'), ('configuration.evaluate'), ('users.read'), ('users.write'),
                            ('users.disable'), ('users.unlock'), ('users.recovery'), ('roles.read'),
                            ('roles.write'), ('roles.permissions'), ('grants.read'), ('grants.revoke'),
                            ('sessions.read'), ('sessions.revoke'), ('audit.read'), ('keys.read'),
                            ('administrators.assign'), ('users.delete')
                        ) AS old_bundle(required)
                        EXCEPT SELECT "ClaimValue" COLLATE "C" FROM "platform"."AspNetRoleClaims" WHERE "RoleId" = platform_role
                            AND "ClaimType" COLLATE "C" = 'identityplatform.permission') THEN
                        RAISE EXCEPTION 'Incompatible platform administrator bundle';
                    END IF;
                    INSERT INTO "platform"."AspNetRoleClaims" ("RoleId","ClaimType","ClaimValue")
                        VALUES (platform_role,'identityplatform.permission','applications.preapprove');
                    UPDATE "platform"."AspNetRoles" SET "ConcurrencyStamp" = gen_random_uuid()::text WHERE "Id" = platform_role;
                    UPDATE "platform"."AdministratorGovernance" SET "AuthorityRevision" = "AuthorityRevision" + 1 WHERE "Id" = 1;
                END $$;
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
                    IF EXISTS (SELECT 1 FROM "platform"."AdministratorBootstrapReceipt" WHERE "BundleVersion" NOT IN (1, 2)) THEN
                        RAISE EXCEPTION 'A newer bootstrap receipt prevents preapproval downgrade';
                    END IF;
                    SELECT "Id" INTO STRICT platform_role FROM "platform"."AspNetRoles"
                        WHERE "Name" COLLATE "C" = 'PlatformAdministrator' AND "NormalizedName" COLLATE "C" = 'PLATFORMADMINISTRATOR';
                    DELETE FROM "platform"."AspNetRoleClaims" WHERE "RoleId" = platform_role
                        AND "ClaimType" COLLATE "C" = 'identityplatform.permission' AND "ClaimValue" COLLATE "C" = 'applications.preapprove';
                    GET DIAGNOSTICS removed = ROW_COUNT;
                    IF removed <> 1 THEN RAISE EXCEPTION 'Missing or duplicate preapproval permission'; END IF;
                    UPDATE "platform"."AspNetRoles" SET "ConcurrencyStamp" = gen_random_uuid()::text WHERE "Id" = platform_role;
                    UPDATE "platform"."AdministratorGovernance" SET "AuthorityRevision" = "AuthorityRevision" + 1 WHERE "Id" = 1;
                END $$;
                """);
        }
    }
}
