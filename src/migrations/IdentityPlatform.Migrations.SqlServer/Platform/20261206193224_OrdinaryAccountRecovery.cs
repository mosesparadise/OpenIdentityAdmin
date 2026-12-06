using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IdentityPlatform.Migrations.SqlServer.Platform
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
                    UserId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Binding = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                    ConfirmAddress = table.Column<bool>(type: "bit", nullable: false),
                    ExpiresAt = table.Column<long>(type: "bigint", nullable: false),
                    NextAttemptAt = table.Column<long>(type: "bigint", nullable: false),
                    Attempts = table.Column<int>(type: "int", nullable: false),
                    Verifier = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: true),
                    Delivered = table.Column<bool>(type: "bit", nullable: false),
                    Consumed = table.Column<bool>(type: "bit", nullable: false),
                    Revision = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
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
                IF EXISTS (SELECT 1 FROM [platform].[RecoveryRequest] WITH (TABLOCKX, HOLDLOCK)
                    WHERE [Consumed] = 0 AND [ExpiresAt] > DATEDIFF_BIG(SECOND, '19700101', SYSUTCDATETIME()))
                    THROW 51000, 'Pending account recovery prevents downgrade', 1;
                """);
            migrationBuilder.DropTable(
                name: "RecoveryRequest",
                schema: "platform");
        }
    }
}
