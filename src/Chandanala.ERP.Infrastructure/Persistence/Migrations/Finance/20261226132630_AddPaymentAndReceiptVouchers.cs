using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chandanala.ERP.Infrastructure.Persistence.Migrations.Finance
{
    /// <inheritdoc />
    public partial class AddPaymentAndReceiptVouchers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "payment_vouchers",
                schema: "finance",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    VoucherNumber = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    SupplierId = table.Column<Guid>(type: "uuid", nullable: false),
                    PaymentDate = table.Column<DateOnly>(type: "date", nullable: false),
                    PaymentMode = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    ReferenceNumber = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    TotalAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    AllocatedAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Remarks = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    ApprovedBy = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    ApprovedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    SettledBy = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    SettledAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    LinkedJournalEntryId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    LastModifiedUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    LastModifiedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_payment_vouchers", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "receipt_vouchers",
                schema: "finance",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    VoucherNumber = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                    ReceiptDate = table.Column<DateOnly>(type: "date", nullable: false),
                    PaymentMode = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    ReferenceNumber = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    TotalAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    AllocatedAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Remarks = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    ApprovedBy = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    ApprovedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    SettledBy = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    SettledAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    LinkedJournalEntryId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    LastModifiedUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    LastModifiedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_receipt_vouchers", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "payment_allocations",
                schema: "finance",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PaymentVoucherId = table.Column<Guid>(type: "uuid", nullable: false),
                    TargetType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    TargetId = table.Column<Guid>(type: "uuid", nullable: false),
                    TargetReferenceNumber = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    AllocatedAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_payment_allocations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_payment_allocations_payment_vouchers_PaymentVoucherId",
                        column: x => x.PaymentVoucherId,
                        principalSchema: "finance",
                        principalTable: "payment_vouchers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "receipt_allocations",
                schema: "finance",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ReceiptVoucherId = table.Column<Guid>(type: "uuid", nullable: false),
                    TargetType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    TargetId = table.Column<Guid>(type: "uuid", nullable: false),
                    TargetReferenceNumber = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    AllocatedAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_receipt_allocations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_receipt_allocations_receipt_vouchers_ReceiptVoucherId",
                        column: x => x.ReceiptVoucherId,
                        principalSchema: "finance",
                        principalTable: "receipt_vouchers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_payment_allocations_PaymentVoucherId",
                schema: "finance",
                table: "payment_allocations",
                column: "PaymentVoucherId");

            migrationBuilder.CreateIndex(
                name: "IX_payment_allocations_TargetType_TargetId",
                schema: "finance",
                table: "payment_allocations",
                columns: new[] { "TargetType", "TargetId" });

            migrationBuilder.CreateIndex(
                name: "IX_payment_vouchers_PaymentDate",
                schema: "finance",
                table: "payment_vouchers",
                column: "PaymentDate");

            migrationBuilder.CreateIndex(
                name: "IX_payment_vouchers_Status",
                schema: "finance",
                table: "payment_vouchers",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_payment_vouchers_SupplierId",
                schema: "finance",
                table: "payment_vouchers",
                column: "SupplierId");

            migrationBuilder.CreateIndex(
                name: "IX_payment_vouchers_VoucherNumber",
                schema: "finance",
                table: "payment_vouchers",
                column: "VoucherNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_receipt_allocations_ReceiptVoucherId",
                schema: "finance",
                table: "receipt_allocations",
                column: "ReceiptVoucherId");

            migrationBuilder.CreateIndex(
                name: "IX_receipt_allocations_TargetType_TargetId",
                schema: "finance",
                table: "receipt_allocations",
                columns: new[] { "TargetType", "TargetId" });

            migrationBuilder.CreateIndex(
                name: "IX_receipt_vouchers_CustomerId",
                schema: "finance",
                table: "receipt_vouchers",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_receipt_vouchers_ReceiptDate",
                schema: "finance",
                table: "receipt_vouchers",
                column: "ReceiptDate");

            migrationBuilder.CreateIndex(
                name: "IX_receipt_vouchers_Status",
                schema: "finance",
                table: "receipt_vouchers",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_receipt_vouchers_VoucherNumber",
                schema: "finance",
                table: "receipt_vouchers",
                column: "VoucherNumber",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "payment_allocations",
                schema: "finance");

            migrationBuilder.DropTable(
                name: "receipt_allocations",
                schema: "finance");

            migrationBuilder.DropTable(
                name: "payment_vouchers",
                schema: "finance");

            migrationBuilder.DropTable(
                name: "receipt_vouchers",
                schema: "finance");
        }
    }
}
