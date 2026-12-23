using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chandanala.ERP.Infrastructure.Persistence.Migrations.Catalog
{
    /// <inheritdoc />
    public partial class AddManufacturerComplianceAndAddressFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "City",
                schema: "catalog",
                table: "Manufacturer",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "GSTNumber",
                schema: "catalog",
                table: "Manufacturer",
                type: "character varying(15)",
                maxLength: 15,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LicenseNumber",
                schema: "catalog",
                table: "Manufacturer",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Pincode",
                schema: "catalog",
                table: "Manufacturer",
                type: "character varying(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ShortName",
                schema: "catalog",
                table: "Manufacturer",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "State",
                schema: "catalog",
                table: "Manufacturer",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "City",
                schema: "catalog",
                table: "Manufacturer");

            migrationBuilder.DropColumn(
                name: "GSTNumber",
                schema: "catalog",
                table: "Manufacturer");

            migrationBuilder.DropColumn(
                name: "LicenseNumber",
                schema: "catalog",
                table: "Manufacturer");

            migrationBuilder.DropColumn(
                name: "Pincode",
                schema: "catalog",
                table: "Manufacturer");

            migrationBuilder.DropColumn(
                name: "ShortName",
                schema: "catalog",
                table: "Manufacturer");

            migrationBuilder.DropColumn(
                name: "State",
                schema: "catalog",
                table: "Manufacturer");
        }
    }
}
