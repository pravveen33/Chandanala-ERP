using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chandanala.ERP.Infrastructure.Persistence.Migrations.Operations
{
    /// <inheritdoc />
    public partial class AddInventoryLocationsAndBatchLocationId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "LocationId",
                schema: "operations",
                table: "batches",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "inventory_locations",
                schema: "operations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    LocationType = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    ParentLocationId = table.Column<Guid>(type: "uuid", nullable: true),
                    IsRetailSellable = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    LastModifiedUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    LastModifiedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_inventory_locations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_inventory_locations_inventory_locations_ParentLocationId",
                        column: x => x.ParentLocationId,
                        principalSchema: "operations",
                        principalTable: "inventory_locations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_batches_LocationId",
                schema: "operations",
                table: "batches",
                column: "LocationId");

            migrationBuilder.CreateIndex(
                name: "IX_inventory_locations_Code",
                schema: "operations",
                table: "inventory_locations",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_inventory_locations_LocationType_IsRetailSellable_IsActive",
                schema: "operations",
                table: "inventory_locations",
                columns: new[] { "LocationType", "IsRetailSellable", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_inventory_locations_ParentLocationId",
                schema: "operations",
                table: "inventory_locations",
                column: "ParentLocationId");

            migrationBuilder.AddForeignKey(
                name: "FK_batches_inventory_locations_LocationId",
                schema: "operations",
                table: "batches",
                column: "LocationId",
                principalSchema: "operations",
                principalTable: "inventory_locations",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_batches_inventory_locations_LocationId",
                schema: "operations",
                table: "batches");

            migrationBuilder.DropTable(
                name: "inventory_locations",
                schema: "operations");

            migrationBuilder.DropIndex(
                name: "IX_batches_LocationId",
                schema: "operations",
                table: "batches");

            migrationBuilder.DropColumn(
                name: "LocationId",
                schema: "operations",
                table: "batches");
        }
    }
}
