using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chandanala.ERP.Infrastructure.Persistence.Migrations.Operations
{
    /// <inheritdoc />
    public partial class AddBatchPtrPts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "Ptr",
                schema: "operations",
                table: "batches",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Pts",
                schema: "operations",
                table: "batches",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Ptr",
                schema: "operations",
                table: "batches");

            migrationBuilder.DropColumn(
                name: "Pts",
                schema: "operations",
                table: "batches");
        }
    }
}
