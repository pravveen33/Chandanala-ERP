using Chandanala.ERP.Domain.AiFabric.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chandanala.ERP.Infrastructure.AiFabric.Configurations;

public sealed class AiUsageRecordConfiguration : IEntityTypeConfiguration<AiUsageRecord>
{
    public void Configure(EntityTypeBuilder<AiUsageRecord> builder)
    {
        builder.ToTable("ai_usage_records", "aifabric");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.CorrelationId).HasMaxLength(80).IsRequired();
        builder.Property(x => x.TenantId).HasColumnName("tenant_id").HasMaxLength(80).IsRequired();
        builder.Property(x => x.UserId).HasMaxLength(120).IsRequired();
        builder.Property(x => x.ModuleName).HasColumnName("module_name").HasMaxLength(80).IsRequired();
        builder.Property(x => x.TaskType).HasMaxLength(80).IsRequired();
        builder.Property(x => x.ProviderName).HasMaxLength(60).IsRequired();
        builder.Property(x => x.ModelId).HasMaxLength(120).IsRequired();
        builder.Property(x => x.PromptTemplateId).HasMaxLength(120);
        builder.Property(x => x.PromptVersion).HasMaxLength(40);
        builder.Property(x => x.EstimatedCostUsd).HasPrecision(18, 6);
        builder.Property(x => x.EstimatedCostInr).HasPrecision(18, 4);
        builder.Property(x => x.CacheStatus).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.CreatedAt).HasColumnName("created_at").IsRequired();

        builder.HasIndex(x => new { x.TenantId, x.ModuleName, x.CreatedAt });
    }
}
