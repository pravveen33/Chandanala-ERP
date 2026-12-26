using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Chandanala.ERP.Infrastructure.Persistence.Migrations.Core
{
    /// <inheritdoc />
    public partial class AddModuleToggleRegistry : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "core");

            migrationBuilder.CreateTable(
                name: "module_toggle_audit_logs",
                schema: "core",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ModuleKey = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    OldIsEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    NewIsEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    ChangedBy = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    ApprovedBy = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    ChangedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_module_toggle_audit_logs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "module_toggles",
                schema: "core",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ModuleKey = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    DisplayName = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    Tier = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    IsEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    DependsOnKeys = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    ChangedBy = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    ApprovedBy = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    EffectiveFromUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_module_toggles", x => x.Id);
                });

            migrationBuilder.InsertData(
                schema: "core",
                table: "module_toggles",
                columns: new[] { "Id", "ApprovedBy", "ChangedBy", "DependsOnKeys", "DisplayName", "EffectiveFromUtc", "IsEnabled", "ModuleKey", "Reason", "Tier", "UpdatedAtUtc", "Version" },
                values: new object[,]
                {
                    { new Guid("11111111-1111-1111-1111-000000000001"), "system", "system", "", "Wholesale Operations", new DateTimeOffset(new DateTime(2026, 8, 21, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), true, "D1_Wholesale", "D1-D9 baseline", "Foundational", new DateTimeOffset(new DateTime(2026, 8, 21, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 1 },
                    { new Guid("11111111-1111-1111-1111-000000000002"), "system", "system", "", "Retail POS", new DateTimeOffset(new DateTime(2026, 8, 21, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), true, "D2_RetailPos", "D1-D9 baseline", "Operational", new DateTimeOffset(new DateTime(2026, 8, 21, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 1 },
                    { new Guid("11111111-1111-1111-1111-000000000003"), "system", "system", "", "Inventory & Batch Management", new DateTimeOffset(new DateTime(2026, 8, 21, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), true, "D3_Inventory", "D1-D9 baseline", "Foundational", new DateTimeOffset(new DateTime(2026, 8, 21, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 1 },
                    { new Guid("11111111-1111-1111-1111-000000000004"), "system", "system", "", "Commercial Operations", new DateTimeOffset(new DateTime(2026, 8, 21, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), true, "D4_CommercialOps", "D1-D9 baseline", "Foundational", new DateTimeOffset(new DateTime(2026, 8, 21, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 1 },
                    { new Guid("11111111-1111-1111-1111-000000000005"), "system", "system", "", "Regulatory Compliance", new DateTimeOffset(new DateTime(2026, 8, 21, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), true, "D5_Compliance", "D1-D9 baseline", "Foundational", new DateTimeOffset(new DateTime(2026, 8, 21, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 1 },
                    { new Guid("11111111-1111-1111-1111-000000000006"), "system", "system", "", "Interoperability", new DateTimeOffset(new DateTime(2026, 8, 21, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), true, "D6_Interoperability", "D1-D9 baseline", "Foundational", new DateTimeOffset(new DateTime(2026, 8, 21, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 1 },
                    { new Guid("11111111-1111-1111-1111-000000000007"), "system", "system", "", "Edge Sync & Recovery", new DateTimeOffset(new DateTime(2026, 8, 21, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), true, "D7_EdgeSyncRecovery", "D1-D9 baseline", "Foundational", new DateTimeOffset(new DateTime(2026, 8, 21, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 1 },
                    { new Guid("11111111-1111-1111-1111-000000000008"), "system", "system", "", "Identity, Audit & Security", new DateTimeOffset(new DateTime(2026, 8, 21, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), true, "D8_IdentityAuditSecurity", "D1-D9 baseline", "Foundational", new DateTimeOffset(new DateTime(2026, 8, 21, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 1 },
                    { new Guid("11111111-1111-1111-1111-000000000009"), "system", "system", "", "Optional AI Capabilities", new DateTimeOffset(new DateTime(2026, 8, 21, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), false, "D9_OptionalAI", "Fail-closed default", "Optional", new DateTimeOffset(new DateTime(2026, 8, 21, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 1 },
                    { new Guid("11111111-1111-1111-1111-000000000010"), "system", "system", "D9_OptionalAI", "Document Intelligence", new DateTimeOffset(new DateTime(2026, 8, 21, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), false, "DocIntel", "Fail-closed default", "Optional", new DateTimeOffset(new DateTime(2026, 8, 21, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 1 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_module_toggle_audit_logs_ChangedAtUtc",
                schema: "core",
                table: "module_toggle_audit_logs",
                column: "ChangedAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_module_toggle_audit_logs_ModuleKey",
                schema: "core",
                table: "module_toggle_audit_logs",
                column: "ModuleKey");

            migrationBuilder.CreateIndex(
                name: "IX_module_toggles_ModuleKey",
                schema: "core",
                table: "module_toggles",
                column: "ModuleKey",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "module_toggle_audit_logs",
                schema: "core");

            migrationBuilder.DropTable(
                name: "module_toggles",
                schema: "core");
        }
    }
}
