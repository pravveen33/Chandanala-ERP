using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chandanala.ERP.Infrastructure.Persistence.Migrations.Core
{
    /// <inheritdoc />
    public partial class AddOrganizationProfileForSignup : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "organization_profiles",
                schema: "core",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnerUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    BusinessName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    BusinessType = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    OwnerFullName = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    MobileNumber = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Email = table.Column<string>(type: "character varying(180)", maxLength: 180, nullable: false),
                    DrugLicenceNo20B = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    DrugLicenceNo21B = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    DrugLicenceValidTill = table.Column<DateOnly>(type: "date", nullable: true),
                    Gstin = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: true),
                    PanNumber = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    FssaiNumber = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    RegisteredPharmacistName = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    PharmacistRegistrationNo = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    AddressLine1 = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    City = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    State = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Pincode = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_organization_profiles", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_organization_profiles_Gstin",
                schema: "core",
                table: "organization_profiles",
                column: "Gstin",
                unique: true,
                filter: "\"Gstin\" IS NOT NULL AND \"Gstin\" <> ''");

            migrationBuilder.CreateIndex(
                name: "IX_organization_profiles_OwnerUserId",
                schema: "core",
                table: "organization_profiles",
                column: "OwnerUserId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "organization_profiles",
                schema: "core");
        }
    }
}
