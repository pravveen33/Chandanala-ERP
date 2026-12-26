using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chandanala.ERP.Infrastructure.Persistence.Migrations.Procurement
{
    /// <inheritdoc />
    public partial class AddPurchaseReturns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "purchase_returns",
                schema: "procurement",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ReturnNumber = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    OriginalPurchaseId = table.Column<Guid>(type: "uuid", nullable: false),
                    OriginalInvoiceNumber = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    SupplierId = table.Column<Guid>(type: "uuid", nullable: false),
                    ReturnDate = table.Column<DateOnly>(type: "date", nullable: false),
                    TotalAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    ApprovedBy = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    ApprovedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    LinkedCreditNoteId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    LastModifiedUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    LastModifiedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_purchase_returns", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "purchase_return_items",
                schema: "procurement",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PurchaseReturnId = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicineId = table.Column<Guid>(type: "uuid", nullable: false),
                    BatchId = table.Column<Guid>(type: "uuid", nullable: false),
                    BatchNumber = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Quantity = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                    UnitRate = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    GstAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    LineTotal = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_purchase_return_items", x => x.Id);
                    table.ForeignKey(
                        name: "FK_purchase_return_items_purchase_returns_PurchaseReturnId",
                        column: x => x.PurchaseReturnId,
                        principalSchema: "procurement",
                        principalTable: "purchase_returns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_purchase_return_items_BatchId",
                schema: "procurement",
                table: "purchase_return_items",
                column: "BatchId");

            migrationBuilder.CreateIndex(
                name: "IX_purchase_return_items_MedicineId",
                schema: "procurement",
                table: "purchase_return_items",
                column: "MedicineId");

            migrationBuilder.CreateIndex(
                name: "IX_purchase_return_items_PurchaseReturnId",
                schema: "procurement",
                table: "purchase_return_items",
                column: "PurchaseReturnId");

            migrationBuilder.CreateIndex(
                name: "IX_purchase_returns_OriginalPurchaseId",
                schema: "procurement",
                table: "purchase_returns",
                column: "OriginalPurchaseId");

            migrationBuilder.CreateIndex(
                name: "IX_purchase_returns_ReturnNumber",
                schema: "procurement",
                table: "purchase_returns",
                column: "ReturnNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_purchase_returns_Status",
                schema: "procurement",
                table: "purchase_returns",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_purchase_returns_SupplierId",
                schema: "procurement",
                table: "purchase_returns",
                column: "SupplierId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "purchase_return_items",
                schema: "procurement");

            migrationBuilder.DropTable(
                name: "purchase_returns",
                schema: "procurement");
        }
    }
}
