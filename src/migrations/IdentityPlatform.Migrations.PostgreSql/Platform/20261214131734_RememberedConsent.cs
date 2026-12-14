using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IdentityPlatform.Migrations.PostgreSql.Platform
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
                type: "character varying(400)",
                maxLength: 400,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                LOCK TABLE "platform"."ManagedLoginInteraction" IN ACCESS EXCLUSIVE MODE;
                DO $guard$
                BEGIN
                    IF EXISTS (SELECT 1 FROM "platform"."ManagedLoginInteraction" WHERE "ConsentAuthorizationId" IS NOT NULL) THEN
                        RAISE EXCEPTION 'Remembered consent bindings still exist';
                    END IF;
                END $guard$;
                """);

            migrationBuilder.DropColumn(
                name: "ConsentAuthorizationId",
                schema: "platform",
                table: "ManagedLoginInteraction");
        }
    }
}
