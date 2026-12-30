using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chandanala.ERP.Infrastructure.Persistence.Migrations.Procurement
{
    /// <inheritdoc />
    public partial class AddPurchaseItemPtrPts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "Ptr",
                schema: "procurement",
                table: "purchase_items",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Pts",
                schema: "procurement",
                table: "purchase_items",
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
                schema: "procurement",
                table: "purchase_items");

            migrationBuilder.DropColumn(
                name: "Pts",
                schema: "procurement",
                table: "purchase_items");
        }
    }
}
