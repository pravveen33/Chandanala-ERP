using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chandanala.ERP.Infrastructure.Persistence.Migrations.Compliance
{
    /// <inheritdoc />
    public partial class AddStatutoryRegistersAndImmutabilityTriggers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "schedule_h1_register",
                schema: "compliance",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EntryNumber = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    RecordedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    SaleId = table.Column<Guid>(type: "uuid", nullable: false),
                    InvoiceNumber = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    PrescriptionId = table.Column<Guid>(type: "uuid", nullable: false),
                    PrescriptionNumber = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    PatientName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    PatientAddress = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    PrescriberName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    PrescriberRegistrationNumber = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    MedicineId = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicineNameSnapshot = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    BatchId = table.Column<Guid>(type: "uuid", nullable: false),
                    BatchNumber = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    QuantityDispensed = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    DispensedByPharmacistId = table.Column<Guid>(type: "uuid", nullable: false),
                    DispensedByPharmacistName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    RetentionUntilDate = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_schedule_h1_register", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "schedule_x_records",
                schema: "compliance",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EntryNumber = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    RecordedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    SaleId = table.Column<Guid>(type: "uuid", nullable: false),
                    InvoiceNumber = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    PrescriptionId = table.Column<Guid>(type: "uuid", nullable: false),
                    PrescriptionNumber = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    PatientName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    PatientAddress = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    PrescriberName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    PrescriberRegistrationNumber = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    MedicineId = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicineNameSnapshot = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    BatchId = table.Column<Guid>(type: "uuid", nullable: false),
                    BatchNumber = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    QuantityDispensed = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    DuplicateCopyReference = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    DuplicateCopySha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    DispensedByPharmacistId = table.Column<Guid>(type: "uuid", nullable: false),
                    DispensedByPharmacistName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    RetentionUntilDate = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_schedule_x_records", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_schedule_h1_register_EntryNumber",
                schema: "compliance",
                table: "schedule_h1_register",
                column: "EntryNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_schedule_h1_register_MedicineId",
                schema: "compliance",
                table: "schedule_h1_register",
                column: "MedicineId");

            migrationBuilder.CreateIndex(
                name: "IX_schedule_h1_register_PrescriptionId",
                schema: "compliance",
                table: "schedule_h1_register",
                column: "PrescriptionId");

            migrationBuilder.CreateIndex(
                name: "IX_schedule_h1_register_RecordedAtUtc",
                schema: "compliance",
                table: "schedule_h1_register",
                column: "RecordedAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_schedule_h1_register_RetentionUntilDate",
                schema: "compliance",
                table: "schedule_h1_register",
                column: "RetentionUntilDate");

            migrationBuilder.CreateIndex(
                name: "IX_schedule_h1_register_SaleId",
                schema: "compliance",
                table: "schedule_h1_register",
                column: "SaleId");

            migrationBuilder.CreateIndex(
                name: "IX_schedule_x_records_EntryNumber",
                schema: "compliance",
                table: "schedule_x_records",
                column: "EntryNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_schedule_x_records_MedicineId",
                schema: "compliance",
                table: "schedule_x_records",
                column: "MedicineId");

            migrationBuilder.CreateIndex(
                name: "IX_schedule_x_records_PrescriptionId",
                schema: "compliance",
                table: "schedule_x_records",
                column: "PrescriptionId");

            migrationBuilder.CreateIndex(
                name: "IX_schedule_x_records_RecordedAtUtc",
                schema: "compliance",
                table: "schedule_x_records",
                column: "RecordedAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_schedule_x_records_RetentionUntilDate",
                schema: "compliance",
                table: "schedule_x_records",
                column: "RetentionUntilDate");

            migrationBuilder.CreateIndex(
                name: "IX_schedule_x_records_SaleId",
                schema: "compliance",
                table: "schedule_x_records",
                column: "SaleId");

            migrationBuilder.Sql(@"
CREATE OR REPLACE FUNCTION compliance.prevent_statutory_mutation()
RETURNS trigger
LANGUAGE plpgsql
AS $$
BEGIN
    RAISE EXCEPTION 'Statutory compliance table %.% is append-only; % is prohibited.', TG_TABLE_SCHEMA, TG_TABLE_NAME, TG_OP;
END;
$$;

DROP TRIGGER IF EXISTS trg_prevent_schedule_h1_register_mutation ON compliance.schedule_h1_register;
CREATE TRIGGER trg_prevent_schedule_h1_register_mutation
BEFORE UPDATE OR DELETE ON compliance.schedule_h1_register
FOR EACH ROW EXECUTE FUNCTION compliance.prevent_statutory_mutation();

DROP TRIGGER IF EXISTS trg_prevent_schedule_x_records_mutation ON compliance.schedule_x_records;
CREATE TRIGGER trg_prevent_schedule_x_records_mutation
BEFORE UPDATE OR DELETE ON compliance.schedule_x_records
FOR EACH ROW EXECUTE FUNCTION compliance.prevent_statutory_mutation();

DROP TRIGGER IF EXISTS trg_prevent_compliance_audit_events_mutation ON compliance.""ComplianceAuditEvents"";
CREATE TRIGGER trg_prevent_compliance_audit_events_mutation
BEFORE UPDATE OR DELETE ON compliance.""ComplianceAuditEvents""
FOR EACH ROW EXECUTE FUNCTION compliance.prevent_statutory_mutation();
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
DROP TRIGGER IF EXISTS trg_prevent_compliance_audit_events_mutation ON compliance.""ComplianceAuditEvents"";
DROP TRIGGER IF EXISTS trg_prevent_schedule_x_records_mutation ON compliance.schedule_x_records;
DROP TRIGGER IF EXISTS trg_prevent_schedule_h1_register_mutation ON compliance.schedule_h1_register;
DROP FUNCTION IF EXISTS compliance.prevent_statutory_mutation();
");

            migrationBuilder.DropTable(
                name: "schedule_h1_register",
                schema: "compliance");

            migrationBuilder.DropTable(
                name: "schedule_x_records",
                schema: "compliance");
        }
    }
}
