using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IdentityPlatform.Migrations.SqlServer.Platform
{
    /// <inheritdoc />
    public partial class OfflineAccessAuthority : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DECLARE @consumed bit = (SELECT [BootstrapConsumed] FROM [platform].[AdministratorGovernance] WITH (UPDLOCK,HOLDLOCK) WHERE [Id] = 1);
                DECLARE @version int = (SELECT [BundleVersion] FROM [platform].[AdministratorBootstrapReceipt] WITH (UPDLOCK,HOLDLOCK) WHERE [Id] = 1);
                IF @consumed IS NULL OR (@consumed = 1 AND @version IS NULL) OR (@consumed = 0 AND @version IS NOT NULL)
                    THROW 51000, 'Inconsistent administrator bootstrap state', 1;
                IF EXISTS (SELECT 1 FROM [platform].[AspNetRoleClaims] WITH (UPDLOCK,HOLDLOCK)
                    WHERE [ClaimType] COLLATE Latin1_General_100_BIN2 = N'identityplatform.permission'
                      AND DATALENGTH([ClaimType]) = DATALENGTH(N'identityplatform.permission')
                      AND [ClaimValue] COLLATE Latin1_General_100_BIN2 = N'applications.offline'
                      AND DATALENGTH([ClaimValue]) = DATALENGTH(N'applications.offline'))
                    THROW 51000, 'Unexpected offline permission', 1;
                IF @consumed = 1
                BEGIN
                    DECLARE @role nvarchar(450) = (SELECT [Id] FROM [platform].[AspNetRoles] WITH (UPDLOCK,HOLDLOCK)
                        WHERE [Name] COLLATE Latin1_General_100_BIN2 = N'PlatformAdministrator' AND DATALENGTH([Name]) = DATALENGTH(N'PlatformAdministrator')
                          AND [NormalizedName] COLLATE Latin1_General_100_BIN2 = N'PLATFORMADMINISTRATOR' AND DATALENGTH([NormalizedName]) = DATALENGTH(N'PLATFORMADMINISTRATOR'));
                    -- Match GovernanceGrants.Trim and reject provider-equivalent role identifiers.
                    DECLARE @spaces nvarchar(25) = NCHAR(9)+NCHAR(10)+NCHAR(11)+NCHAR(12)+NCHAR(13)+NCHAR(32)+NCHAR(133)+NCHAR(160)+NCHAR(5760)
                        +NCHAR(8192)+NCHAR(8193)+NCHAR(8194)+NCHAR(8195)+NCHAR(8196)+NCHAR(8197)+NCHAR(8198)+NCHAR(8199)+NCHAR(8200)+NCHAR(8201)
                        +NCHAR(8202)+NCHAR(8232)+NCHAR(8233)+NCHAR(8239)+NCHAR(8287)+NCHAR(12288);
                    IF EXISTS (SELECT 1 FROM [platform].[AspNetRoleClaims] WITH (UPDLOCK,HOLDLOCK) WHERE [RoleId] = @role AND
                        ([RoleId] COLLATE Latin1_General_100_BIN2 <> @role OR DATALENGTH([RoleId]) <> DATALENGTH(@role) OR
                         (LOWER(TRIM(@spaces FROM [ClaimType] COLLATE Latin1_General_100_BIN2)) = N'identityplatform.permission'
                          AND ([ClaimType] COLLATE Latin1_General_100_BIN2 <> N'identityplatform.permission'
                               OR DATALENGTH([ClaimType]) <> DATALENGTH(N'identityplatform.permission')))))
                        THROW 51000, 'Incompatible administrator permission type or role binding', 1;
                    IF @role IS NULL OR @version NOT IN (1, 2, 3) OR
                       (SELECT COUNT_BIG(*) FROM [platform].[AspNetRoleClaims] WITH (UPDLOCK,HOLDLOCK) WHERE [RoleId] = @role) >= 128 OR
                       (SELECT COUNT_BIG(*) FROM [platform].[AspNetRoleClaims] WITH (UPDLOCK,HOLDLOCK) WHERE [RoleId] = @role
                           AND [ClaimType] COLLATE Latin1_General_100_BIN2 = N'identityplatform.permission' AND DATALENGTH([ClaimType]) = DATALENGTH(N'identityplatform.permission')) <> 27 OR
                       EXISTS (SELECT required COLLATE Latin1_General_100_BIN2, DATALENGTH(required) FROM (VALUES
                            (N'applications.read'), (N'applications.write'), (N'applications.credentials'), (N'applications.disable'),
                            (N'scopes.read'), (N'scopes.write'), (N'audiences.read'), (N'audiences.write'),
                            (N'configuration.read'), (N'configuration.evaluate'), (N'users.read'), (N'users.write'),
                            (N'users.disable'), (N'users.unlock'), (N'users.recovery'), (N'roles.read'),
                            (N'roles.write'), (N'roles.permissions'), (N'grants.read'), (N'grants.revoke'),
                            (N'sessions.read'), (N'sessions.revoke'), (N'audit.read'), (N'keys.read'),
                            (N'administrators.assign'), (N'users.delete'), (N'applications.preapprove')
                        ) AS old_bundle(required)
                        EXCEPT SELECT [ClaimValue] COLLATE Latin1_General_100_BIN2, DATALENGTH([ClaimValue]) FROM [platform].[AspNetRoleClaims] WITH (UPDLOCK,HOLDLOCK)
                          WHERE [RoleId] = @role AND [ClaimType] COLLATE Latin1_General_100_BIN2 = N'identityplatform.permission'
                            AND DATALENGTH([ClaimType]) = DATALENGTH(N'identityplatform.permission'))
                        THROW 51000, 'Incompatible platform administrator bundle', 1;
                    INSERT INTO [platform].[AspNetRoleClaims] ([RoleId],[ClaimType],[ClaimValue]) VALUES (@role,N'identityplatform.permission',N'applications.offline');
                    UPDATE [platform].[AspNetRoles] SET [ConcurrencyStamp] = CONVERT(nvarchar(36),NEWID()) WHERE [Id] = @role;
                    UPDATE [platform].[AdministratorGovernance] SET [AuthorityRevision] = [AuthorityRevision] + 1 WHERE [Id] = 1;
                END;
                """);
            migrationBuilder.CreateTable(
                name: "ApplicationOfflinePolicy",
                schema: "platform",
                columns: table => new
                {
                    ApplicationId = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Mode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Revision = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApplicationOfflinePolicy", x => x.ApplicationId);
                    table.CheckConstraint("CK_ApplicationOfflinePolicy_Disabled", "[Mode] = 'disabled' AND RIGHT([Mode], 1) = 'd' AND [Revision] = 1");
                    table.ForeignKey(
                        name: "FK_ApplicationOfflinePolicy_ApplicationPolicy_ApplicationId",
                        column: x => x.ApplicationId,
                        principalSchema: "platform",
                        principalTable: "ApplicationPolicy",
                        principalColumn: "ApplicationId",
                        onDelete: ReferentialAction.Restrict);
                });
            migrationBuilder.Sql("""
                INSERT INTO [platform].[ApplicationOfflinePolicy] ([ApplicationId], [Mode], [Revision])
                SELECT [ApplicationId], N'disabled', 1 FROM [platform].[ApplicationPolicy] WITH (UPDLOCK, HOLDLOCK)
                WHERE [Profile] IN (N'managed-web-v1', N'managed-web-key-v1') AND RIGHT([Profile], 1) = N'1';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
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
                    IF @version NOT IN (1, 2, 3) THROW 51000, 'A newer bootstrap receipt prevents offline downgrade', 1;
                    IF @role IS NULL THROW 51000, 'Incompatible platform administrator bundle', 1;
                    DELETE FROM [platform].[AspNetRoleClaims] WHERE [RoleId] = @role AND [ClaimType] COLLATE Latin1_General_100_BIN2 = N'identityplatform.permission'
                        AND DATALENGTH([ClaimType]) = DATALENGTH(N'identityplatform.permission') AND [ClaimValue] COLLATE Latin1_General_100_BIN2 = N'applications.offline'
                        AND DATALENGTH([ClaimValue]) = DATALENGTH(N'applications.offline');
                    IF @@ROWCOUNT <> 1 THROW 51000, 'Missing or duplicate offline permission', 1;
                    UPDATE [platform].[AspNetRoles] SET [ConcurrencyStamp] = CONVERT(nvarchar(36),NEWID()) WHERE [Id] = @role;
                    UPDATE [platform].[AdministratorGovernance] SET [AuthorityRevision] = [AuthorityRevision] + 1 WHERE [Id] = 1;
                END;
                """);
            migrationBuilder.Sql("""
                IF EXISTS (SELECT [ApplicationId], DATALENGTH([ApplicationId]) FROM [platform].[ApplicationPolicy] WITH (UPDLOCK, HOLDLOCK)
                    WHERE [Profile] IN (N'managed-web-v1', N'managed-web-key-v1') AND RIGHT([Profile], 1) = N'1'
                    EXCEPT SELECT [ApplicationId], DATALENGTH([ApplicationId]) FROM [platform].[ApplicationOfflinePolicy] WITH (UPDLOCK, HOLDLOCK)
                        WHERE [Mode] = N'disabled' AND DATALENGTH([Mode]) = DATALENGTH(N'disabled') AND [Revision] = 1)
                    OR EXISTS (SELECT [ApplicationId], DATALENGTH([ApplicationId]) FROM [platform].[ApplicationOfflinePolicy] WITH (UPDLOCK, HOLDLOCK)
                        EXCEPT SELECT [ApplicationId], DATALENGTH([ApplicationId]) FROM [platform].[ApplicationPolicy] WITH (UPDLOCK, HOLDLOCK)
                        WHERE [Profile] IN (N'managed-web-v1', N'managed-web-key-v1') AND RIGHT([Profile], 1) = N'1')
                    THROW 51000, 'Unexpected offline policy state prevents downgrade', 1;
                """);
            migrationBuilder.DropTable(
                name: "ApplicationOfflinePolicy",
                schema: "platform");
        }
    }
}
