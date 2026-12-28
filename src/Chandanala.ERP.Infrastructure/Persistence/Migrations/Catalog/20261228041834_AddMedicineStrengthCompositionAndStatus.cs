using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chandanala.ERP.Infrastructure.Persistence.Migrations.Catalog
{
    /// <inheritdoc />
    public partial class AddMedicineStrengthCompositionAndStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Composition",
                schema: "catalog",
                table: "Medicines",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Division",
                schema: "catalog",
                table: "Medicines",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Status",
                schema: "catalog",
                table: "Medicines",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Active");

            migrationBuilder.AddColumn<string>(
                name: "Strength",
                schema: "catalog",
                table: "Medicines",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "WholesalePrice",
                schema: "catalog",
                table: "Medicines",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Medicines_Barcode",
                schema: "catalog",
                table: "Medicines",
                column: "Barcode",
                unique: true,
                filter: "\"Barcode\" IS NOT NULL AND \"Barcode\" <> ''");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Medicines_Barcode",
                schema: "catalog",
                table: "Medicines");

            migrationBuilder.DropColumn(
                name: "Composition",
                schema: "catalog",
                table: "Medicines");

            migrationBuilder.DropColumn(
                name: "Division",
                schema: "catalog",
                table: "Medicines");

            migrationBuilder.DropColumn(
                name: "Status",
                schema: "catalog",
                table: "Medicines");

            migrationBuilder.DropColumn(
                name: "Strength",
                schema: "catalog",
                table: "Medicines");

            migrationBuilder.DropColumn(
                name: "WholesalePrice",
                schema: "catalog",
                table: "Medicines");
        }
    }
}
