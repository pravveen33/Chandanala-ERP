using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chandanala.ERP.Infrastructure.Persistence.Migrations.Operations
{
    /// <inheritdoc />
    public partial class AddBatchStatusAndReservedQuantity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ReservedQuantity",
                schema: "operations",
                table: "batches",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "Status",
                schema: "operations",
                table: "batches",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Active");

            migrationBuilder.AddColumn<string>(
                name: "StatusReason",
                schema: "operations",
                table: "batches",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ReservedQuantity",
                schema: "operations",
                table: "batches");

            migrationBuilder.DropColumn(
                name: "Status",
                schema: "operations",
                table: "batches");

            migrationBuilder.DropColumn(
                name: "StatusReason",
                schema: "operations",
                table: "batches");
        }
    }
}
