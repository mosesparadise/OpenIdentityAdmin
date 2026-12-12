using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace IdentityPlatform.Migrations.PostgreSql.Platform
{
    /// <inheritdoc />
    public partial class OptionalPublicRegistration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "RegistrationRequest",
                schema: "platform",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Recipient = table.Column<string>(type: "character varying(64)", unicode: false, maxLength: 64, nullable: false),
                    Envelope = table.Column<byte[]>(type: "bytea", maxLength: 2048, nullable: false),
                    ExpiresAt = table.Column<long>(type: "bigint", nullable: false),
                    NextAttempt = table.Column<long>(type: "bigint", nullable: false),
                    Attempts = table.Column<int>(type: "integer", nullable: false),
                    Delivered = table.Column<bool>(type: "boolean", nullable: false),
                    Revision = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RegistrationRequest", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RegistrationWindow",
                schema: "platform",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false),
                    StartedAt = table.Column<long>(type: "bigint", nullable: false),
                    Attempts = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RegistrationWindow", x => x.Id);
                });

            migrationBuilder.InsertData(
                schema: "platform",
                table: "RegistrationWindow",
                columns: new[] { "Id", "Attempts", "StartedAt" },
                values: new object[,]
                {
                    { 1, 0, 0L },
                    { 2, 0, 0L }
                });

            migrationBuilder.CreateIndex(
                name: "IX_RegistrationRequest_Delivered_NextAttempt",
                schema: "platform",
                table: "RegistrationRequest",
                columns: new[] { "Delivered", "NextAttempt" });

            migrationBuilder.CreateIndex(
                name: "IX_RegistrationRequest_ExpiresAt",
                schema: "platform",
                table: "RegistrationRequest",
                column: "ExpiresAt");

            migrationBuilder.CreateIndex(
                name: "IX_RegistrationRequest_Recipient",
                schema: "platform",
                table: "RegistrationRequest",
                column: "Recipient",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                LOCK TABLE "platform"."RegistrationRequest" IN ACCESS EXCLUSIVE MODE;
                DO $guard$
                BEGIN
                    IF EXISTS (SELECT 1 FROM "platform"."RegistrationRequest") THEN
                        RAISE EXCEPTION 'Registration requests still exist';
                    END IF;
                END $guard$;
                """);

            migrationBuilder.DropTable(
                name: "RegistrationRequest",
                schema: "platform");

            migrationBuilder.DropTable(
                name: "RegistrationWindow",
                schema: "platform");
        }
    }
}
