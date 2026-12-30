using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chandanala.ERP.Infrastructure.Persistence.Migrations.Operations
{
    /// <inheritdoc />
    public partial class AddStockTransfers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "stock_transfers",
                schema: "operations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TransferNumber = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    FromLocationId = table.Column<Guid>(type: "uuid", nullable: false),
                    ToLocationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false, defaultValue: "Draft"),
                    Notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    DispatchedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    ReceivedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    CancelledAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    LastModifiedUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    LastModifiedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_stock_transfers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_stock_transfers_inventory_locations_FromLocationId",
                        column: x => x.FromLocationId,
                        principalSchema: "operations",
                        principalTable: "inventory_locations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_stock_transfers_inventory_locations_ToLocationId",
                        column: x => x.ToLocationId,
                        principalSchema: "operations",
                        principalTable: "inventory_locations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "stock_transfer_lines",
                schema: "operations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    StockTransferId = table.Column<Guid>(type: "uuid", nullable: false),
                    BatchId = table.Column<Guid>(type: "uuid", nullable: false),
                    Quantity = table.Column<int>(type: "integer", nullable: false),
                    ReceivedQuantity = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    CreatedUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    LastModifiedUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    LastModifiedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_stock_transfer_lines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_stock_transfer_lines_batches_BatchId",
                        column: x => x.BatchId,
                        principalSchema: "operations",
                        principalTable: "batches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_stock_transfer_lines_stock_transfers_StockTransferId",
                        column: x => x.StockTransferId,
                        principalSchema: "operations",
                        principalTable: "stock_transfers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_stock_transfer_lines_BatchId",
                schema: "operations",
                table: "stock_transfer_lines",
                column: "BatchId");

            migrationBuilder.CreateIndex(
                name: "IX_stock_transfer_lines_StockTransferId_BatchId",
                schema: "operations",
                table: "stock_transfer_lines",
                columns: new[] { "StockTransferId", "BatchId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_stock_transfers_FromLocationId",
                schema: "operations",
                table: "stock_transfers",
                column: "FromLocationId");

            migrationBuilder.CreateIndex(
                name: "IX_stock_transfers_Status_FromLocationId",
                schema: "operations",
                table: "stock_transfers",
                columns: new[] { "Status", "FromLocationId" });

            migrationBuilder.CreateIndex(
                name: "IX_stock_transfers_Status_ToLocationId",
                schema: "operations",
                table: "stock_transfers",
                columns: new[] { "Status", "ToLocationId" });

            migrationBuilder.CreateIndex(
                name: "IX_stock_transfers_ToLocationId",
                schema: "operations",
                table: "stock_transfers",
                column: "ToLocationId");

            migrationBuilder.CreateIndex(
                name: "IX_stock_transfers_TransferNumber",
                schema: "operations",
                table: "stock_transfers",
                column: "TransferNumber",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "stock_transfer_lines",
                schema: "operations");

            migrationBuilder.DropTable(
                name: "stock_transfers",
                schema: "operations");
        }
    }
}
