using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IdentityPlatform.Migrations.SqlServer.Platform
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
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Subject = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Actor = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Approval = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Snapshot = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Total = table.Column<int>(type: "int", nullable: false),
                    Processed = table.Column<int>(type: "int", nullable: false),
                    Revision = table.Column<long>(type: "bigint", nullable: false),
                    Sequence = table.Column<long>(type: "bigint", nullable: false),
                    ObservedAt = table.Column<long>(type: "bigint", nullable: false),
                    State = table.Column<int>(type: "int", nullable: false),
                    Failure = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubjectGrantJob", x => x.Id);
                    table.CheckConstraint("CK_SubjectGrantJob_Progress", "[Total] >= [Processed] AND [Processed] >= 0 AND [Revision] > 0 AND [Sequence] > 0 AND (([State] = 4 AND [Total] = [Processed]) OR ([State] IN (1,2,3) AND [Processed] < [Total])) AND (([State] = 3 AND [Failure] BETWEEN 1 AND 4) OR ([State] <> 3 AND [Failure] = 0))");
                });

            migrationBuilder.CreateTable(
                name: "SubjectGrantApproval",
                schema: "platform",
                columns: table => new
                {
                    RequestKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    JobId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AuditId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false)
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
                    JobId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AuthorizationId = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false, collation: "Latin1_General_100_BIN2"),
                    ApplicationId = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Processed = table.Column<bool>(type: "bit", nullable: false)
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
                IF EXISTS (SELECT 1 FROM [platform].[SubjectGrantJob] WITH (TABLOCKX, HOLDLOCK))
                    THROW 51000, 'Subject revocation history prevents downgrade', 1;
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
