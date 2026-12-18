using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IdentityPlatform.Migrations.PostgreSql.Platform
{
    /// <inheritdoc />
    public partial class AuditDelivery : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AuditDispatch",
                schema: "platform",
                columns: table => new
                {
                    Journal = table.Column<int>(type: "integer", nullable: false),
                    EventId = table.Column<Guid>(type: "uuid", nullable: false),
                    Revision = table.Column<Guid>(type: "uuid", nullable: false),
                    Attempts = table.Column<int>(type: "integer", nullable: false),
                    DueAt = table.Column<long>(type: "bigint", nullable: true),
                    DeliveredAt = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditDispatch", x => new { x.Journal, x.EventId });
                    table.CheckConstraint("CK_AuditDispatch_State", "\"Journal\" = 1 AND \"Attempts\" BETWEEN 1 AND 6 AND ((\"DueAt\" IS NULL AND \"DeliveredAt\" IS NOT NULL) OR (\"DueAt\" IS NOT NULL AND \"DeliveredAt\" IS NULL))");
                });

            migrationBuilder.CreateIndex(
                name: "IX_AuditDispatch_Journal_DueAt_EventId",
                schema: "platform",
                table: "AuditDispatch",
                columns: new[] { "Journal", "DueAt", "EventId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                LOCK TABLE "platform"."AuditDispatch" IN ACCESS EXCLUSIVE MODE;
                DO $$ BEGIN
                    IF EXISTS (SELECT 1 FROM "platform"."AuditDispatch") THEN
                        RAISE EXCEPTION 'Audit delivery history prevents downgrade';
                    END IF;
                END $$;
                """);
            migrationBuilder.DropTable(
                name: "AuditDispatch",
                schema: "platform");
        }
    }
}
