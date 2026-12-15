using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IdentityPlatform.Migrations.SqlServer.Platform
{
    /// <inheritdoc />
    public partial class ConsentPreapprovalPermission : Migration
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
                      AND [ClaimValue] COLLATE Latin1_General_100_BIN2 = N'applications.preapprove'
                      AND DATALENGTH([ClaimValue]) = DATALENGTH(N'applications.preapprove'))
                    THROW 51000, 'Unexpected preapproval permission', 1;
                IF @consumed = 1
                BEGIN
                    DECLARE @role nvarchar(450) = (SELECT [Id] FROM [platform].[AspNetRoles] WITH (UPDLOCK,HOLDLOCK)
                        WHERE [Name] COLLATE Latin1_General_100_BIN2 = N'PlatformAdministrator' AND DATALENGTH([Name]) = DATALENGTH(N'PlatformAdministrator')
                          AND [NormalizedName] COLLATE Latin1_General_100_BIN2 = N'PLATFORMADMINISTRATOR' AND DATALENGTH([NormalizedName]) = DATALENGTH(N'PLATFORMADMINISTRATOR'));
                    IF @role IS NULL OR @version NOT IN (1, 2) OR
                       (SELECT COUNT_BIG(*) FROM [platform].[AspNetRoleClaims] WITH (UPDLOCK,HOLDLOCK) WHERE [RoleId] = @role) >= 128 OR
                       (SELECT COUNT_BIG(*) FROM [platform].[AspNetRoleClaims] WITH (UPDLOCK,HOLDLOCK) WHERE [RoleId] = @role
                           AND [ClaimType] COLLATE Latin1_General_100_BIN2 = N'identityplatform.permission' AND DATALENGTH([ClaimType]) = DATALENGTH(N'identityplatform.permission')) <> 26 OR
                       EXISTS (SELECT required COLLATE Latin1_General_100_BIN2, DATALENGTH(required) FROM (VALUES
                            (N'applications.read'), (N'applications.write'), (N'applications.credentials'), (N'applications.disable'),
                            (N'scopes.read'), (N'scopes.write'), (N'audiences.read'), (N'audiences.write'),
                            (N'configuration.read'), (N'configuration.evaluate'), (N'users.read'), (N'users.write'),
                            (N'users.disable'), (N'users.unlock'), (N'users.recovery'), (N'roles.read'),
                            (N'roles.write'), (N'roles.permissions'), (N'grants.read'), (N'grants.revoke'),
                            (N'sessions.read'), (N'sessions.revoke'), (N'audit.read'), (N'keys.read'),
                            (N'administrators.assign'), (N'users.delete')
                        ) AS old_bundle(required)
                        EXCEPT SELECT [ClaimValue] COLLATE Latin1_General_100_BIN2, DATALENGTH([ClaimValue]) FROM [platform].[AspNetRoleClaims] WITH (UPDLOCK,HOLDLOCK)
                          WHERE [RoleId] = @role AND [ClaimType] COLLATE Latin1_General_100_BIN2 = N'identityplatform.permission'
                            AND DATALENGTH([ClaimType]) = DATALENGTH(N'identityplatform.permission'))
                        THROW 51000, 'Incompatible platform administrator bundle', 1;
                    INSERT INTO [platform].[AspNetRoleClaims] ([RoleId],[ClaimType],[ClaimValue]) VALUES (@role,N'identityplatform.permission',N'applications.preapprove');
                    UPDATE [platform].[AspNetRoles] SET [ConcurrencyStamp] = CONVERT(nvarchar(36),NEWID()) WHERE [Id] = @role;
                    UPDATE [platform].[AdministratorGovernance] SET [AuthorityRevision] = [AuthorityRevision] + 1 WHERE [Id] = 1;
                END;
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
                    IF @version NOT IN (1, 2) THROW 51000, 'A newer bootstrap receipt prevents preapproval downgrade', 1;
                    IF @role IS NULL THROW 51000, 'Incompatible platform administrator bundle', 1;
                    DELETE FROM [platform].[AspNetRoleClaims] WHERE [RoleId] = @role AND [ClaimType] COLLATE Latin1_General_100_BIN2 = N'identityplatform.permission'
                        AND DATALENGTH([ClaimType]) = DATALENGTH(N'identityplatform.permission') AND [ClaimValue] COLLATE Latin1_General_100_BIN2 = N'applications.preapprove'
                        AND DATALENGTH([ClaimValue]) = DATALENGTH(N'applications.preapprove');
                    IF @@ROWCOUNT <> 1 THROW 51000, 'Missing or duplicate preapproval permission', 1;
                    UPDATE [platform].[AspNetRoles] SET [ConcurrencyStamp] = CONVERT(nvarchar(36),NEWID()) WHERE [Id] = @role;
                    UPDATE [platform].[AdministratorGovernance] SET [AuthorityRevision] = [AuthorityRevision] + 1 WHERE [Id] = 1;
                END;
                """);
        }
    }
}
