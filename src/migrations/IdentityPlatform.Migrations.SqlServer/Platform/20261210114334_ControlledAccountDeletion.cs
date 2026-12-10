using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IdentityPlatform.Migrations.SqlServer.Platform
{
    /// <inheritdoc />
    public partial class ControlledAccountDeletion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DECLARE @consumed bit = (SELECT [BootstrapConsumed] FROM [platform].[AdministratorGovernance] WITH (UPDLOCK,HOLDLOCK) WHERE [Id] = 1);
                DECLARE @version int = (SELECT [BundleVersion] FROM [platform].[AdministratorBootstrapReceipt] WITH (UPDLOCK,HOLDLOCK) WHERE [Id] = 1);
                IF @consumed IS NULL OR (@consumed = 1 AND @version IS NULL) OR (@consumed = 0 AND @version IS NOT NULL)
                    THROW 51000, 'Inconsistent administrator bootstrap state', 1;
                IF @consumed = 1
                BEGIN
                    DECLARE @role nvarchar(450) = (SELECT [Id] FROM [platform].[AspNetRoles] WITH (UPDLOCK,HOLDLOCK)
                        WHERE [Name] COLLATE Latin1_General_100_BIN2 = N'PlatformAdministrator' AND DATALENGTH([Name]) = DATALENGTH(N'PlatformAdministrator')
                          AND [NormalizedName] COLLATE Latin1_General_100_BIN2 = N'PLATFORMADMINISTRATOR' AND DATALENGTH([NormalizedName]) = DATALENGTH(N'PLATFORMADMINISTRATOR'));
                    IF @role IS NULL OR @version <> 1 OR
                       (SELECT COUNT_BIG(*) FROM [platform].[AspNetRoleClaims] WITH (UPDLOCK,HOLDLOCK) WHERE [RoleId] = @role
                           AND [ClaimType] COLLATE Latin1_General_100_BIN2 = N'identityplatform.permission' AND DATALENGTH([ClaimType]) = DATALENGTH(N'identityplatform.permission')) <> 25 OR
                       EXISTS (SELECT required COLLATE Latin1_General_100_BIN2, DATALENGTH(required) FROM (VALUES
                            (N'applications.read'), (N'applications.write'), (N'applications.credentials'), (N'applications.disable'),
                            (N'scopes.read'), (N'scopes.write'), (N'audiences.read'), (N'audiences.write'),
                            (N'configuration.read'), (N'configuration.evaluate'), (N'users.read'), (N'users.write'),
                            (N'users.disable'), (N'users.unlock'), (N'users.recovery'), (N'roles.read'),
                            (N'roles.write'), (N'roles.permissions'), (N'grants.read'), (N'grants.revoke'),
                            (N'sessions.read'), (N'sessions.revoke'), (N'audit.read'), (N'keys.read'),
                            (N'administrators.assign')
                        ) AS old_bundle(required)
                        EXCEPT SELECT [ClaimValue] COLLATE Latin1_General_100_BIN2, DATALENGTH([ClaimValue]) FROM [platform].[AspNetRoleClaims] WITH (UPDLOCK,HOLDLOCK)
                          WHERE [RoleId] = @role AND [ClaimType] COLLATE Latin1_General_100_BIN2 = N'identityplatform.permission'
                            AND DATALENGTH([ClaimType]) = DATALENGTH(N'identityplatform.permission'))
                        THROW 51000, 'Incompatible platform administrator bundle', 1;
                    INSERT INTO [platform].[AspNetRoleClaims] ([RoleId],[ClaimType],[ClaimValue]) VALUES (@role,N'identityplatform.permission',N'users.delete');
                    UPDATE [platform].[AspNetRoles] SET [ConcurrencyStamp] = CONVERT(nvarchar(36),NEWID()) WHERE [Id] = @role;
                    UPDATE [platform].[AdministratorGovernance] SET [AuthorityRevision] = [AuthorityRevision] + 1 WHERE [Id] = 1;
                END;
                """);

            migrationBuilder.CreateTable(
                name: "ClosedAccountSubject",
                schema: "platform",
                columns: table => new
                {
                    SubjectId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false, collation: "Latin1_General_100_BIN2")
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
                    SubjectId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OriginalActorId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    ActorId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    AcceptedVersion = table.Column<string>(type: "varchar(66)", unicode: false, maxLength: 66, nullable: false),
                    State = table.Column<int>(type: "int", nullable: false),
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
                DECLARE @consumed bit = (SELECT [BootstrapConsumed] FROM [platform].[AdministratorGovernance] WITH (UPDLOCK,HOLDLOCK) WHERE [Id] = 1);
                IF EXISTS (SELECT 1 FROM [platform].[ClosedAccountSubject] WITH (TABLOCKX,HOLDLOCK))
                 OR EXISTS (SELECT 1 FROM [platform].[AccountDeletionJob] WITH (TABLOCKX,HOLDLOCK))
                 OR EXISTS (SELECT 1 FROM [platform].[AdministratorBootstrapReceipt] WITH (UPDLOCK,HOLDLOCK) WHERE [BundleVersion] <> 1)
                    THROW 51000, 'Account deletion evidence or a newer bootstrap receipt prevents downgrade', 1;
                IF @consumed = 1
                BEGIN
                    DECLARE @role nvarchar(450) = (SELECT [Id] FROM [platform].[AspNetRoles] WITH (UPDLOCK,HOLDLOCK)
                        WHERE [Name] COLLATE Latin1_General_100_BIN2 = N'PlatformAdministrator' AND DATALENGTH([Name]) = DATALENGTH(N'PlatformAdministrator')
                          AND [NormalizedName] COLLATE Latin1_General_100_BIN2 = N'PLATFORMADMINISTRATOR' AND DATALENGTH([NormalizedName]) = DATALENGTH(N'PLATFORMADMINISTRATOR'));
                    IF @role IS NULL THROW 51000, 'Incompatible platform administrator bundle', 1;
                    DELETE FROM [platform].[AspNetRoleClaims] WHERE [RoleId] = @role AND [ClaimType] COLLATE Latin1_General_100_BIN2 = N'identityplatform.permission'
                        AND DATALENGTH([ClaimType]) = DATALENGTH(N'identityplatform.permission') AND [ClaimValue] COLLATE Latin1_General_100_BIN2 = N'users.delete'
                        AND DATALENGTH([ClaimValue]) = DATALENGTH(N'users.delete');
                    UPDATE [platform].[AspNetRoles] SET [ConcurrencyStamp] = CONVERT(nvarchar(36),NEWID()) WHERE [Id] = @role;
                    UPDATE [platform].[AdministratorGovernance] SET [AuthorityRevision] = [AuthorityRevision] + 1 WHERE [Id] = 1;
                END;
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
