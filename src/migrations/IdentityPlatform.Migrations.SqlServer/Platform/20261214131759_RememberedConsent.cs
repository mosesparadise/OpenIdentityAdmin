using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IdentityPlatform.Migrations.SqlServer.Platform
{
    /// <inheritdoc />
    public partial class RememberedConsent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ConsentAuthorizationId",
                schema: "platform",
                table: "ManagedLoginInteraction",
                type: "nvarchar(400)",
                maxLength: 400,
                nullable: true,
                collation: "Latin1_General_100_BIN2");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM [platform].[ManagedLoginInteraction] WITH (TABLOCKX, HOLDLOCK) WHERE [ConsentAuthorizationId] IS NOT NULL)
                    THROW 51000, 'Remembered consent bindings still exist', 1;
                """);

            migrationBuilder.DropColumn(
                name: "ConsentAuthorizationId",
                schema: "platform",
                table: "ManagedLoginInteraction");
        }
    }
}
