using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chandanala.ERP.Infrastructure.Persistence.Migrations.Catalog
{
    /// <inheritdoc />
    public partial class AddMedicineProductChannels : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AllowDistributionSale",
                schema: "catalog",
                table: "Medicines",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "AllowRetailSale",
                schema: "catalog",
                table: "Medicines",
                type: "boolean",
                nullable: false,
                defaultValue: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AllowDistributionSale",
                schema: "catalog",
                table: "Medicines");

            migrationBuilder.DropColumn(
                name: "AllowRetailSale",
                schema: "catalog",
                table: "Medicines");
        }
    }
}
