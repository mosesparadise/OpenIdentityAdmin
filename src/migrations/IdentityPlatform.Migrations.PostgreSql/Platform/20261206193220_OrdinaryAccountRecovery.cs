using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IdentityPlatform.Migrations.PostgreSql.Platform
{
    /// <inheritdoc />
    public partial class OrdinaryAccountRecovery : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "RecoveryRequest",
                schema: "platform",
                columns: table => new
                {
                    UserId = table.Column<string>(type: "text", nullable: false),
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Binding = table.Column<string>(type: "character varying(64)", unicode: false, maxLength: 64, nullable: false),
                    ConfirmAddress = table.Column<bool>(type: "boolean", nullable: false),
                    ExpiresAt = table.Column<long>(type: "bigint", nullable: false),
                    NextAttemptAt = table.Column<long>(type: "bigint", nullable: false),
                    Attempts = table.Column<int>(type: "integer", nullable: false),
                    Verifier = table.Column<string>(type: "character varying(64)", unicode: false, maxLength: 64, nullable: true),
                    Delivered = table.Column<bool>(type: "boolean", nullable: false),
                    Consumed = table.Column<bool>(type: "boolean", nullable: false),
                    Revision = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecoveryRequest", x => x.UserId);
                    table.ForeignKey(
                        name: "FK_RecoveryRequest_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalSchema: "platform",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RecoveryRequest_Consumed_Delivered_NextAttemptAt",
                schema: "platform",
                table: "RecoveryRequest",
                columns: new[] { "Consumed", "Delivered", "NextAttemptAt" });

            migrationBuilder.CreateIndex(
                name: "IX_RecoveryRequest_Id",
                schema: "platform",
                table: "RecoveryRequest",
                column: "Id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                LOCK TABLE "platform"."RecoveryRequest" IN ACCESS EXCLUSIVE MODE;
                DO $$ BEGIN
                    IF EXISTS (SELECT 1 FROM "platform"."RecoveryRequest" WHERE NOT "Consumed" AND "ExpiresAt" > EXTRACT(EPOCH FROM NOW())) THEN
                        RAISE EXCEPTION 'Pending account recovery prevents downgrade';
                    END IF;
                END $$;
                """);
            migrationBuilder.DropTable(
                name: "RecoveryRequest",
                schema: "platform");
        }
    }
}
