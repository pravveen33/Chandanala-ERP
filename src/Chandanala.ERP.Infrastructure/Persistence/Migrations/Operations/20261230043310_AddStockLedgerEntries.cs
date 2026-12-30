using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chandanala.ERP.Infrastructure.Persistence.Migrations.Operations
{
    /// <inheritdoc />
    public partial class AddStockLedgerEntries : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "stock_ledger_entries",
                schema: "operations",
                columns: table => new
                {
                    EntryId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    BatchNumber = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    ExpiryDate = table.Column<DateOnly>(type: "date", nullable: false),
                    TabletsPerStrip = table.Column<int>(type: "integer", nullable: false),
                    DeltaTablets = table.Column<int>(type: "integer", nullable: false),
                    Type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    ReferenceDocNo = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    SnapshotHsnCode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    SnapshotScheduleCategory = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    SnapshotStorageType = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    SnapshotRequiresPrescription = table.Column<bool>(type: "boolean", nullable: true),
                    SnapshotIndexSource = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_stock_ledger_entries", x => x.EntryId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_stock_ledger_entries_ProductId_BatchNumber_CreatedAtUtc",
                schema: "operations",
                table: "stock_ledger_entries",
                columns: new[] { "ProductId", "BatchNumber", "CreatedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "stock_ledger_entries",
                schema: "operations");
        }
    }
}
