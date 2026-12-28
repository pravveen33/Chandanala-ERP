using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chandanala.ERP.Infrastructure.Persistence.Migrations.Catalog
{
    /// <inheritdoc />
    public partial class AddMedicineClassificationMasters : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "PackagingTypeId",
                schema: "catalog",
                table: "Medicines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReleaseTypeId",
                schema: "catalog",
                table: "Medicines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RouteOfAdministrationId",
                schema: "catalog",
                table: "Medicines",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PackagingType",
                schema: "catalog",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    CreatedUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    LastModifiedUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    LastModifiedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PackagingType", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ReleaseType",
                schema: "catalog",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    CreatedUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    LastModifiedUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    LastModifiedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReleaseType", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RouteOfAdministration",
                schema: "catalog",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    CreatedUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    LastModifiedUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    LastModifiedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RouteOfAdministration", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PackagingType_Code",
                schema: "catalog",
                table: "PackagingType",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReleaseType_Code",
                schema: "catalog",
                table: "ReleaseType",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RouteOfAdministration_Code",
                schema: "catalog",
                table: "RouteOfAdministration",
                column: "Code",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PackagingType",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "ReleaseType",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "RouteOfAdministration",
                schema: "catalog");

            migrationBuilder.DropColumn(
                name: "PackagingTypeId",
                schema: "catalog",
                table: "Medicines");

            migrationBuilder.DropColumn(
                name: "ReleaseTypeId",
                schema: "catalog",
                table: "Medicines");

            migrationBuilder.DropColumn(
                name: "RouteOfAdministrationId",
                schema: "catalog",
                table: "Medicines");
        }
    }
}
