using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IdentityPlatform.Migrations.PostgreSql.Platform
{
    /// <inheritdoc />
    public partial class SubjectRevocation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SubjectGrantJob",
                schema: "platform",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Subject = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    Actor = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    Approval = table.Column<Guid>(type: "uuid", nullable: false),
                    Snapshot = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Total = table.Column<int>(type: "integer", nullable: false),
                    Processed = table.Column<int>(type: "integer", nullable: false),
                    Revision = table.Column<long>(type: "bigint", nullable: false),
                    Sequence = table.Column<long>(type: "bigint", nullable: false),
                    ObservedAt = table.Column<long>(type: "bigint", nullable: false),
                    State = table.Column<int>(type: "integer", nullable: false),
                    Failure = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubjectGrantJob", x => x.Id);
                    table.CheckConstraint("CK_SubjectGrantJob_Progress", "\"Total\" >= \"Processed\" AND \"Processed\" >= 0 AND \"Revision\" > 0 AND \"Sequence\" > 0 AND ((\"State\" = 4 AND \"Total\" = \"Processed\") OR (\"State\" IN (1,2,3) AND \"Processed\" < \"Total\")) AND ((\"State\" = 3 AND \"Failure\" BETWEEN 1 AND 4) OR (\"State\" <> 3 AND \"Failure\" = 0))");
                });

            migrationBuilder.CreateTable(
                name: "SubjectGrantApproval",
                schema: "platform",
                columns: table => new
                {
                    RequestKey = table.Column<Guid>(type: "uuid", nullable: false),
                    JobId = table.Column<Guid>(type: "uuid", nullable: false),
                    AuditId = table.Column<Guid>(type: "uuid", nullable: false),
                    RequestHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubjectGrantApproval", x => x.RequestKey);
                    table.ForeignKey(
                        name: "FK_SubjectGrantApproval_SecurityAuditIntent_AuditId",
                        column: x => x.AuditId,
                        principalSchema: "platform",
                        principalTable: "SecurityAuditIntent",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SubjectGrantApproval_SubjectGrantJob_JobId",
                        column: x => x.JobId,
                        principalSchema: "platform",
                        principalTable: "SubjectGrantJob",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SubjectGrantTarget",
                schema: "platform",
                columns: table => new
                {
                    JobId = table.Column<Guid>(type: "uuid", nullable: false),
                    AuthorizationId = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: false),
                    ApplicationId = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: false),
                    Processed = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubjectGrantTarget", x => new { x.JobId, x.AuthorizationId });
                    table.ForeignKey(
                        name: "FK_SubjectGrantTarget_SubjectGrantJob_JobId",
                        column: x => x.JobId,
                        principalSchema: "platform",
                        principalTable: "SubjectGrantJob",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SubjectGrantApproval_AuditId",
                schema: "platform",
                table: "SubjectGrantApproval",
                column: "AuditId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SubjectGrantApproval_JobId",
                schema: "platform",
                table: "SubjectGrantApproval",
                column: "JobId");

            migrationBuilder.CreateIndex(
                name: "IX_SubjectGrantJob_State_ObservedAt",
                schema: "platform",
                table: "SubjectGrantJob",
                columns: new[] { "State", "ObservedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_SubjectGrantJob_Subject_Sequence",
                schema: "platform",
                table: "SubjectGrantJob",
                columns: new[] { "Subject", "Sequence" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SubjectGrantTarget_AuthorizationId_Processed",
                schema: "platform",
                table: "SubjectGrantTarget",
                columns: new[] { "AuthorizationId", "Processed" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                LOCK TABLE "platform"."SubjectGrantJob" IN ACCESS EXCLUSIVE MODE;
                DO $$ BEGIN
                    IF EXISTS (SELECT 1 FROM "platform"."SubjectGrantJob") THEN
                        RAISE EXCEPTION 'Subject revocation history prevents downgrade';
                    END IF;
                END $$;
                """);
            migrationBuilder.DropTable(
                name: "SubjectGrantApproval",
                schema: "platform");

            migrationBuilder.DropTable(
                name: "SubjectGrantTarget",
                schema: "platform");

            migrationBuilder.DropTable(
                name: "SubjectGrantJob",
                schema: "platform");
        }
    }
}
