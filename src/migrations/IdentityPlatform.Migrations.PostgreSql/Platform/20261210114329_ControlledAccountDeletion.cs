using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IdentityPlatform.Migrations.PostgreSql.Platform
{
    /// <inheritdoc />
    public partial class ControlledAccountDeletion : Migration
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
                    IF NOT EXISTS (SELECT 1 FROM "platform"."AdministratorBootstrapReceipt") THEN RETURN; END IF;
                    SELECT "Id" INTO STRICT platform_role FROM "platform"."AspNetRoles"
                        WHERE "Name" COLLATE "C" = 'PlatformAdministrator' AND "NormalizedName" COLLATE "C" = 'PLATFORMADMINISTRATOR';
                    IF (SELECT "BundleVersion" FROM "platform"."AdministratorBootstrapReceipt") <> 1 OR
                       (SELECT count(*) FROM "platform"."AspNetRoleClaims" WHERE "RoleId" = platform_role
                            AND "ClaimType" COLLATE "C" = 'identityplatform.permission') <> 25 OR
                       EXISTS (SELECT required FROM (VALUES
                            ('applications.read'), ('applications.write'), ('applications.credentials'), ('applications.disable'),
                            ('scopes.read'), ('scopes.write'), ('audiences.read'), ('audiences.write'),
                            ('configuration.read'), ('configuration.evaluate'), ('users.read'), ('users.write'),
                            ('users.disable'), ('users.unlock'), ('users.recovery'), ('roles.read'),
                            ('roles.write'), ('roles.permissions'), ('grants.read'), ('grants.revoke'),
                            ('sessions.read'), ('sessions.revoke'), ('audit.read'), ('keys.read'),
                            ('administrators.assign')
                        ) AS old_bundle(required)
                        EXCEPT SELECT "ClaimValue" COLLATE "C" FROM "platform"."AspNetRoleClaims" WHERE "RoleId" = platform_role
                            AND "ClaimType" COLLATE "C" = 'identityplatform.permission') THEN
                        RAISE EXCEPTION 'Incompatible platform administrator bundle';
                    END IF;
                    INSERT INTO "platform"."AspNetRoleClaims" ("RoleId","ClaimType","ClaimValue")
                        VALUES (platform_role,'identityplatform.permission','users.delete');
                    UPDATE "platform"."AspNetRoles" SET "ConcurrencyStamp" = gen_random_uuid()::text WHERE "Id" = platform_role;
                    UPDATE "platform"."AdministratorGovernance" SET "AuthorityRevision" = "AuthorityRevision" + 1 WHERE "Id" = 1;
                END $$;
                """);

            migrationBuilder.CreateTable(
                name: "ClosedAccountSubject",
                schema: "platform",
                columns: table => new
                {
                    SubjectId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false, collation: "C")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClosedAccountSubject", x => x.SubjectId);
                });

            migrationBuilder.CreateTable(
                name: "AccountDeletionJob",
                schema: "platform",
                columns: table => new
                {
                    SubjectId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false, collation: "C"),
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OriginalActorId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    ActorId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    AcceptedVersion = table.Column<string>(type: "character varying(66)", unicode: false, maxLength: 66, nullable: false),
                    State = table.Column<int>(type: "integer", nullable: false),
                    AcceptedAt = table.Column<long>(type: "bigint", nullable: false),
                    UpdatedAt = table.Column<long>(type: "bigint", nullable: false),
                    Revision = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccountDeletionJob", x => x.SubjectId);
                    table.ForeignKey(
                        name: "FK_AccountDeletionJob_ClosedAccountSubject_SubjectId",
                        column: x => x.SubjectId,
                        principalSchema: "platform",
                        principalTable: "ClosedAccountSubject",
                        principalColumn: "SubjectId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AccountDeletionJob_Id",
                schema: "platform",
                table: "AccountDeletionJob",
                column: "Id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AccountDeletionJob_State_UpdatedAt_Id",
                schema: "platform",
                table: "AccountDeletionJob",
                columns: new[] { "State", "UpdatedAt", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                LOCK TABLE "platform"."ClosedAccountSubject", "platform"."AccountDeletionJob" IN ACCESS EXCLUSIVE MODE;
                LOCK TABLE "platform"."AdministratorGovernance", "platform"."AdministratorBootstrapReceipt",
                    "platform"."AspNetRoles", "platform"."AspNetRoleClaims" IN SHARE ROW EXCLUSIVE MODE;
                DO $$
                DECLARE platform_role text;
                BEGIN
                    IF EXISTS (SELECT 1 FROM "platform"."ClosedAccountSubject") OR EXISTS (SELECT 1 FROM "platform"."AccountDeletionJob")
                        OR EXISTS (SELECT 1 FROM "platform"."AdministratorBootstrapReceipt" WHERE "BundleVersion" <> 1) THEN
                        RAISE EXCEPTION 'Account deletion evidence or a newer bootstrap receipt prevents downgrade';
                    END IF;
                    IF NOT EXISTS (SELECT 1 FROM "platform"."AdministratorBootstrapReceipt") THEN RETURN; END IF;
                    SELECT "Id" INTO STRICT platform_role FROM "platform"."AspNetRoles"
                        WHERE "Name" COLLATE "C" = 'PlatformAdministrator' AND "NormalizedName" COLLATE "C" = 'PLATFORMADMINISTRATOR';
                    DELETE FROM "platform"."AspNetRoleClaims" WHERE "RoleId" = platform_role
                        AND "ClaimType" COLLATE "C" = 'identityplatform.permission' AND "ClaimValue" COLLATE "C" = 'users.delete';
                    UPDATE "platform"."AspNetRoles" SET "ConcurrencyStamp" = gen_random_uuid()::text WHERE "Id" = platform_role;
                    UPDATE "platform"."AdministratorGovernance" SET "AuthorityRevision" = "AuthorityRevision" + 1 WHERE "Id" = 1;
                END $$;
                """);

            migrationBuilder.DropTable(
                name: "AccountDeletionJob",
                schema: "platform");

            migrationBuilder.DropTable(
                name: "ClosedAccountSubject",
                schema: "platform");
        }
    }
}
