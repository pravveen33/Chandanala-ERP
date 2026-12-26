using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chandanala.ERP.Infrastructure.Persistence.Migrations.Catalog
{
    /// <inheritdoc />
    public partial class AddMedicineRegulatoryClassificationFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ApplicableLicenceRequirements",
                schema: "catalog",
                table: "Medicines",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ClassificationEffectiveDate",
                schema: "catalog",
                table: "Medicines",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ClassificationVerificationStatus",
                schema: "catalog",
                table: "Medicines",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "Draft");

            migrationBuilder.AddColumn<string>(
                name: "ControlledDrugClassification",
                schema: "catalog",
                table: "Medicines",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "None");

            migrationBuilder.AddColumn<string>(
                name: "DispensingRestrictions",
                schema: "catalog",
                table: "Medicines",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "PharmacistValidationRequired",
                schema: "catalog",
                table: "Medicines",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "RegulatoryReference",
                schema: "catalog",
                table: "Medicines",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ApplicableLicenceRequirements",
                schema: "catalog",
                table: "Medicines");

            migrationBuilder.DropColumn(
                name: "ClassificationEffectiveDate",
                schema: "catalog",
                table: "Medicines");

            migrationBuilder.DropColumn(
                name: "ClassificationVerificationStatus",
                schema: "catalog",
                table: "Medicines");

            migrationBuilder.DropColumn(
                name: "ControlledDrugClassification",
                schema: "catalog",
                table: "Medicines");

            migrationBuilder.DropColumn(
                name: "DispensingRestrictions",
                schema: "catalog",
                table: "Medicines");

            migrationBuilder.DropColumn(
                name: "PharmacistValidationRequired",
                schema: "catalog",
                table: "Medicines");

            migrationBuilder.DropColumn(
                name: "RegulatoryReference",
                schema: "catalog",
                table: "Medicines");
        }
    }
}
