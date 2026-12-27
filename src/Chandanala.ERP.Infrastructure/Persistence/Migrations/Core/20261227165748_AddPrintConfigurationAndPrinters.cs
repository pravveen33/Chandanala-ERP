using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chandanala.ERP.Infrastructure.Persistence.Migrations.Core
{
    /// <inheritdoc />
    public partial class AddPrintConfigurationAndPrinters : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "printer_profiles",
                schema: "core",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Category = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    LocationRole = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    ConnectionType = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    PaperSize = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    IsDefault = table.Column<bool>(type: "boolean", nullable: false),
                    PrintQuality = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    IsEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    LastTestStatus = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    CreatedUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    LastModifiedUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    LastModifiedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_printer_profiles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "print_configurations",
                schema: "core",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ProfileType = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    PaperSize = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Orientation = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Copies = table.Column<int>(type: "integer", nullable: false),
                    MarginTopMm = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false),
                    MarginRightMm = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false),
                    MarginBottomMm = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false),
                    MarginLeftMm = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false),
                    FontScale = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ShowLogo = table.Column<bool>(type: "boolean", nullable: false),
                    ShowAiPharmacistIcon = table.Column<bool>(type: "boolean", nullable: false),
                    ShowGstDetails = table.Column<bool>(type: "boolean", nullable: false),
                    ShowBarcodeQr = table.Column<bool>(type: "boolean", nullable: false),
                    PreviewBeforePrint = table.Column<bool>(type: "boolean", nullable: false),
                    AutoPrint = table.Column<bool>(type: "boolean", nullable: false),
                    DuplicateWatermarkText = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    HeaderText = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    FooterText = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    CustomTerms = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    DefaultPrinterProfileId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    LastModifiedUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    LastModifiedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_print_configurations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_print_configurations_printer_profiles_DefaultPrinterProfile~",
                        column: x => x.DefaultPrinterProfileId,
                        principalSchema: "core",
                        principalTable: "printer_profiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_print_configurations_DefaultPrinterProfileId",
                schema: "core",
                table: "print_configurations",
                column: "DefaultPrinterProfileId");

            migrationBuilder.CreateIndex(
                name: "IX_print_configurations_ProfileType",
                schema: "core",
                table: "print_configurations",
                column: "ProfileType",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_printer_profiles_Name",
                schema: "core",
                table: "printer_profiles",
                column: "Name",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "print_configurations",
                schema: "core");

            migrationBuilder.DropTable(
                name: "printer_profiles",
                schema: "core");
        }
    }
}
