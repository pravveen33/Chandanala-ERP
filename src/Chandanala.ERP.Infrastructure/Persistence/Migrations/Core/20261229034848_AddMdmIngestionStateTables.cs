using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chandanala.ERP.Infrastructure.Persistence.Migrations.Core
{
    /// <inheritdoc />
    public partial class AddMdmIngestionStateTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "mdm");

            migrationBuilder.CreateTable(
                name: "external_entity_references",
                schema: "mdm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SourceSystem = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    EntityType = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    ExternalId = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    CanonicalEntityId = table.Column<Guid>(type: "uuid", nullable: false),
                    SourceFiscalYear = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    SourceSha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_external_entity_references", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "reconciliation_exceptions",
                schema: "mdm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BatchId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    SourceFiscalYear = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    SourceFile = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    EntityType = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    NormalizedKey = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    ExceptionCode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Severity = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    RecordedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_reconciliation_exceptions", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_external_entity_references_SourceSystem_EntityType_External~",
                schema: "mdm",
                table: "external_entity_references",
                columns: new[] { "SourceSystem", "EntityType", "ExternalId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_reconciliation_exceptions_batch_recorded",
                schema: "mdm",
                table: "reconciliation_exceptions",
                columns: new[] { "BatchId", "RecordedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_reconciliation_exceptions_fy_code_severity",
                schema: "mdm",
                table: "reconciliation_exceptions",
                columns: new[] { "SourceFiscalYear", "ExceptionCode", "Severity" });

            migrationBuilder.CreateIndex(
                name: "UX_reconciliation_exceptions_natural_key",
                schema: "mdm",
                table: "reconciliation_exceptions",
                columns: new[] { "BatchId", "SourceFiscalYear", "SourceFile", "EntityType", "NormalizedKey", "ExceptionCode" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "external_entity_references",
                schema: "mdm");

            migrationBuilder.DropTable(
                name: "reconciliation_exceptions",
                schema: "mdm");
        }
    }
}
