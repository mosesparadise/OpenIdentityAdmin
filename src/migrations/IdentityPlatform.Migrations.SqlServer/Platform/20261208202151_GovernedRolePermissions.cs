using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IdentityPlatform.Migrations.SqlServer.Platform
{
    /// <inheritdoc />
    public partial class GovernedRolePermissions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "RolePermissionAuditDetail",
                schema: "platform",
                columns: table => new
                {
                    AuditId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Permission = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: false),
                    ReviewedAuthorityRevision = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RolePermissionAuditDetail", x => x.AuditId);
                    table.ForeignKey(
                        name: "FK_RolePermissionAuditDetail_SecurityAuditIntent_AuditId",
                        column: x => x.AuditId,
                        principalSchema: "platform",
                        principalTable: "SecurityAuditIntent",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RolePermissionIntent",
                schema: "platform",
                columns: table => new
                {
                    Handle = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false),
                    ActorId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Payload = table.Column<string>(type: "nvarchar(max)", maxLength: 16384, nullable: false),
                    CreatedAt = table.Column<long>(type: "bigint", nullable: false),
                    ExpiresAt = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RolePermissionIntent", x => x.Handle);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RolePermissionIntent_ActorId",
                schema: "platform",
                table: "RolePermissionIntent",
                column: "ActorId");

            migrationBuilder.CreateIndex(
                name: "IX_RolePermissionIntent_ExpiresAt",
                schema: "platform",
                table: "RolePermissionIntent",
                column: "ExpiresAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM [platform].[RolePermissionAuditDetail] WITH (TABLOCKX, HOLDLOCK))
                    OR EXISTS (SELECT 1 FROM [platform].[RolePermissionIntent] WITH (TABLOCKX, HOLDLOCK)
                        WHERE [ExpiresAt] > DATEDIFF_BIG(SECOND, '19700101', SYSUTCDATETIME()))
                    THROW 51000, 'Role permission history or pending confirmations prevent downgrade', 1;
                """);
            migrationBuilder.DropTable(
                name: "RolePermissionAuditDetail",
                schema: "platform");

            migrationBuilder.DropTable(
                name: "RolePermissionIntent",
                schema: "platform");
        }
    }
}
