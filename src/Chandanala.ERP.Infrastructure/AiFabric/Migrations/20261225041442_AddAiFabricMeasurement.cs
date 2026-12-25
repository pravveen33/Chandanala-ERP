using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chandanala.ERP.Infrastructure.AiFabric.Migrations
{
    /// <inheritdoc />
    public partial class AddAiFabricMeasurement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "aifabric");

            migrationBuilder.CreateTable(
                name: "ai_budget_policies",
                schema: "aifabric",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    scope_type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    scope_key = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    MaxTokens = table.Column<long>(type: "bigint", nullable: false),
                    MaxCostUsd = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                    MaxRetries = table.Column<int>(type: "integer", nullable: false),
                    AlertThresholdPct = table.Column<int>(type: "integer", nullable: false),
                    ActionOnExceed = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    LastModifiedUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    LastModifiedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ai_budget_policies", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ai_model_registry",
                schema: "aifabric",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    model_id = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Provider = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Tier = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    SupportsPrefixCache = table.Column<bool>(type: "boolean", nullable: false),
                    SupportsStructuredJson = table.Column<bool>(type: "boolean", nullable: false),
                    InputCostPer1M = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                    CachedInputCostPer1M = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                    OutputCostPer1M = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                    MaxContextTokens = table.Column<int>(type: "integer", nullable: false),
                    IsEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    LastModifiedUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    LastModifiedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ai_model_registry", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ai_usage_records",
                schema: "aifabric",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CorrelationId = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    tenant_id = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    UserId = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    module_name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    TaskType = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    ProviderName = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    ModelId = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    PromptTemplateId = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    PromptVersion = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    InputTokens = table.Column<int>(type: "integer", nullable: false),
                    CachedInputTokens = table.Column<int>(type: "integer", nullable: false),
                    OutputTokens = table.Column<int>(type: "integer", nullable: false),
                    ReasoningTokens = table.Column<int>(type: "integer", nullable: false),
                    RetryAttempt = table.Column<int>(type: "integer", nullable: false),
                    EstimatedCostUsd = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                    EstimatedCostInr = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    LatencyMs = table.Column<int>(type: "integer", nullable: false),
                    CacheStatus = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    LastModifiedUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    LastModifiedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ai_usage_records", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ai_budget_policies_scope_type_scope_key_is_active",
                schema: "aifabric",
                table: "ai_budget_policies",
                columns: new[] { "scope_type", "scope_key", "is_active" });

            migrationBuilder.CreateIndex(
                name: "IX_ai_model_registry_model_id",
                schema: "aifabric",
                table: "ai_model_registry",
                column: "model_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ai_usage_records_tenant_id_module_name_created_at",
                schema: "aifabric",
                table: "ai_usage_records",
                columns: new[] { "tenant_id", "module_name", "created_at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ai_budget_policies",
                schema: "aifabric");

            migrationBuilder.DropTable(
                name: "ai_model_registry",
                schema: "aifabric");

            migrationBuilder.DropTable(
                name: "ai_usage_records",
                schema: "aifabric");
        }
    }
}
