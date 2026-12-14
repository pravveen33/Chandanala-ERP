using Microsoft.EntityFrameworkCore.Migrations;
#nullable disable
namespace Chandanala.ERP.Web.Migrations
{
    /// <inheritdoc />
    public partial class ReconcilePackagingMasterConfigurations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "Symbol",
                table: "UnitOfMeasures",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");
            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "UnitOfMeasures",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");
            migrationBuilder.AlterColumn<string>(
                name: "Code",
                table: "UnitOfMeasures",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");
            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "PackTypes",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");
            migrationBuilder.AlterColumn<string>(
                name: "Code",
                table: "PackTypes",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");
            migrationBuilder.Sql(
                """CREATE UNIQUE INDEX IF NOT EXISTS "IX_UnitOfMeasures_Code" ON "UnitOfMeasures" ("Code");""");
            migrationBuilder.Sql(
                """CREATE UNIQUE INDEX IF NOT EXISTS "IX_PackTypes_Code" ON "PackTypes" ("Code");""");
        }
        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """DROP INDEX IF EXISTS "IX_UnitOfMeasures_Code";""");
            migrationBuilder.Sql(
                """DROP INDEX IF EXISTS "IX_PackTypes_Code";""");
            migrationBuilder.AlterColumn<string>(
                name: "Symbol",
                table: "UnitOfMeasures",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(20)",
                oldMaxLength: 20);
            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "UnitOfMeasures",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldMaxLength: 100);
            migrationBuilder.AlterColumn<string>(
                name: "Code",
                table: "UnitOfMeasures",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(20)",
                oldMaxLength: 20);
            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "PackTypes",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldMaxLength: 100);
            migrationBuilder.AlterColumn<string>(
                name: "Code",
                table: "PackTypes",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(20)",
                oldMaxLength: 20);
        }
    }
}