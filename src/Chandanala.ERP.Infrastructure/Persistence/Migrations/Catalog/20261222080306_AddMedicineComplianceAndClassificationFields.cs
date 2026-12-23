using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chandanala.ERP.Infrastructure.Persistence.Migrations.Catalog
{
    /// <inheritdoc />
    public partial class AddMedicineComplianceAndClassificationFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "GstPercent",
                schema: "catalog",
                table: "Medicines",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "HsnCode",
                schema: "catalog",
                table: "Medicines",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PackSizeId",
                schema: "catalog",
                table: "Medicines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Remarks",
                schema: "catalog",
                table: "Medicines",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "GstPercent",
                schema: "catalog",
                table: "Medicines");

            migrationBuilder.DropColumn(
                name: "HsnCode",
                schema: "catalog",
                table: "Medicines");

            migrationBuilder.DropColumn(
                name: "PackSizeId",
                schema: "catalog",
                table: "Medicines");

            migrationBuilder.DropColumn(
                name: "Remarks",
                schema: "catalog",
                table: "Medicines");
        }
    }
}
