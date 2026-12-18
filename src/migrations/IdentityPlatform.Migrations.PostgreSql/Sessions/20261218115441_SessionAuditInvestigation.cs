using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IdentityPlatform.Migrations.PostgreSql.Sessions
{
    /// <inheritdoc />
    public partial class SessionAuditInvestigation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_BrowserSessionAudit_OccurredAt_Id",
                schema: "bff",
                table: "BrowserSessionAudit",
                columns: new[] { "OccurredAt", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_AdminSessionAudit_OccurredAt_Id",
                schema: "bff",
                table: "AdminSessionAudit",
                columns: new[] { "OccurredAt", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_BrowserSessionAudit_OccurredAt_Id",
                schema: "bff",
                table: "BrowserSessionAudit");

            migrationBuilder.DropIndex(
                name: "IX_AdminSessionAudit_OccurredAt_Id",
                schema: "bff",
                table: "AdminSessionAudit");
        }
    }
}
