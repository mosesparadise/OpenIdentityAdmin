using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IdentityPlatform.Migrations.SqlServer.Platform
{
    /// <inheritdoc />
    public partial class OrdinaryIssuerSession : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "EndedAt",
                schema: "platform",
                table: "LocalIdentitySession",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "OrdinarySignInWindow",
                schema: "platform",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    StartedAt = table.Column<long>(type: "bigint", nullable: false),
                    Attempts = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrdinarySignInWindow", x => x.Id);
                });

            migrationBuilder.InsertData(
                schema: "platform",
                table: "OrdinarySignInWindow",
                columns: new[] { "Id", "Attempts", "StartedAt" },
                values: new object[] { 1, 0, 0L });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DECLARE @window int;
                SELECT @window = [Id] FROM [platform].[OrdinarySignInWindow] WITH (TABLOCKX, HOLDLOCK) WHERE [Id] = 1;
                IF EXISTS (SELECT 1 FROM [platform].[LocalIdentitySession] WITH (TABLOCKX, HOLDLOCK)
                    WHERE [Id] COLLATE Latin1_General_100_BIN2 LIKE N'o1.%' OR [EndedAt] IS NOT NULL)
                    THROW 51000, 'Ordinary issuer session state still exists', 1;
                """);

            migrationBuilder.DropTable(
                name: "OrdinarySignInWindow",
                schema: "platform");

            migrationBuilder.DropColumn(
                name: "EndedAt",
                schema: "platform",
                table: "LocalIdentitySession");
        }
    }
}
