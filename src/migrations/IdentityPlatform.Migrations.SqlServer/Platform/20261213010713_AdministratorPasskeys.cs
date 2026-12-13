using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IdentityPlatform.Migrations.SqlServer.Platform
{
    /// <inheritdoc />
    public partial class AdministratorPasskeys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_AdministratorSession_State",
                schema: "platform",
                table: "AdministratorSession");

            migrationBuilder.CreateTable(
                name: "AdministratorPasskey",
                schema: "platform",
                columns: table => new
                {
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false, collation: "Latin1_General_100_BIN2"),
                    InvalidatedThrough = table.Column<long>(type: "bigint", nullable: false),
                    Binding = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: false, collation: "Latin1_General_100_BIN2")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdministratorPasskey", x => x.UserId);
                    table.ForeignKey(
                        name: "FK_AdministratorPasskey_AdministratorAuthentication_UserId",
                        column: x => x.UserId,
                        principalSchema: "platform",
                        principalTable: "AdministratorAuthentication",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_AdministratorSession_State",
                schema: "platform",
                table: "AdministratorSession",
                sql: "[Generation] > 0 AND [FactorGeneration] > 0 AND [Revision] >= 0 AND [CreatedAt] >= 0 AND [LastActivityAt] >= [CreatedAt] AND [ExpiresAt] > [LastActivityAt] AND (([AuthenticationMethods] = 'pwd otp' AND [PasswordVerifiedAt] >= 0) OR ([AuthenticationMethods] = 'passkey' AND [PasswordVerifiedAt] = 0)) AND [FactorVerifiedAt] >= 0 AND [PasswordVerifiedAt] <= [FactorVerifiedAt] AND [FactorVerifiedAt] <= [CreatedAt]");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM [platform].[AdministratorPasskey] WITH (TABLOCKX, HOLDLOCK)) OR EXISTS (
                    SELECT 1 FROM [platform].[AdministratorSession] WITH (TABLOCKX, HOLDLOCK) WHERE [AuthenticationMethods] = N'passkey')
                    THROW 51000, 'Administrator passkey bindings or sessions still exist', 1;
                """);

            migrationBuilder.DropTable(
                name: "AdministratorPasskey",
                schema: "platform");

            migrationBuilder.DropCheckConstraint(
                name: "CK_AdministratorSession_State",
                schema: "platform",
                table: "AdministratorSession");

            migrationBuilder.AddCheckConstraint(
                name: "CK_AdministratorSession_State",
                schema: "platform",
                table: "AdministratorSession",
                sql: "[Generation] > 0 AND [FactorGeneration] > 0 AND [Revision] >= 0 AND [CreatedAt] >= 0 AND [LastActivityAt] >= [CreatedAt] AND [ExpiresAt] > [LastActivityAt] AND [AuthenticationMethods] = 'pwd otp' AND [PasswordVerifiedAt] >= 0 AND [FactorVerifiedAt] >= 0 AND [PasswordVerifiedAt] <= [FactorVerifiedAt] AND [FactorVerifiedAt] <= [CreatedAt]");
        }
    }
}
