using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chandanala.ERP.Infrastructure.Persistence.Migrations.Finance
{
    /// <inheritdoc />
    public partial class AddLoanLedgerFieldsToCommitments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DueDayOfMonth",
                schema: "finance",
                table: "financial_commitments",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "InterestRatePercent",
                schema: "finance",
                table: "financial_commitments",
                type: "numeric(6,3)",
                precision: 6,
                scale: 3,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LoanType",
                schema: "finance",
                table: "financial_commitments",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "OutstandingBalance",
                schema: "finance",
                table: "financial_commitments",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DueDayOfMonth",
                schema: "finance",
                table: "financial_commitments");

            migrationBuilder.DropColumn(
                name: "InterestRatePercent",
                schema: "finance",
                table: "financial_commitments");

            migrationBuilder.DropColumn(
                name: "LoanType",
                schema: "finance",
                table: "financial_commitments");

            migrationBuilder.DropColumn(
                name: "OutstandingBalance",
                schema: "finance",
                table: "financial_commitments");
        }
    }
}
