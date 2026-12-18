using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IdentityPlatform.Migrations.PostgreSql.Platform
{
    /// <inheritdoc />
    public partial class AuditInvestigation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_SecurityAuditIntent_ActorId_OccurredAt_Id",
                schema: "platform",
                table: "SecurityAuditIntent",
                columns: new[] { "ActorId", "OccurredAt", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_SecurityAuditIntent_OccurredAt_Id",
                schema: "platform",
                table: "SecurityAuditIntent",
                columns: new[] { "OccurredAt", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_SecurityAuditIntent_TargetId_OccurredAt_Id",
                schema: "platform",
                table: "SecurityAuditIntent",
                columns: new[] { "TargetId", "OccurredAt", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_SecurityAuditIntent_ActorId_OccurredAt_Id",
                schema: "platform",
                table: "SecurityAuditIntent");

            migrationBuilder.DropIndex(
                name: "IX_SecurityAuditIntent_OccurredAt_Id",
                schema: "platform",
                table: "SecurityAuditIntent");

            migrationBuilder.DropIndex(
                name: "IX_SecurityAuditIntent_TargetId_OccurredAt_Id",
                schema: "platform",
                table: "SecurityAuditIntent");
        }
    }
}
