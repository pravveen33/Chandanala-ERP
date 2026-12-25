using Chandanala.ERP.Domain.AiFabric.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chandanala.ERP.Infrastructure.AiFabric.Configurations;

public sealed class AiModelRegistryEntryConfiguration : IEntityTypeConfiguration<AiModelRegistryEntry>
{
    public void Configure(EntityTypeBuilder<AiModelRegistryEntry> builder)
    {
        builder.ToTable("ai_model_registry", "aifabric");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.ModelId).HasColumnName("model_id").HasMaxLength(120).IsRequired();
        builder.Property(x => x.Provider).HasMaxLength(60).IsRequired();
        builder.Property(x => x.Tier).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.InputCostPer1M).HasPrecision(18, 6);
        builder.Property(x => x.CachedInputCostPer1M).HasPrecision(18, 6);
        builder.Property(x => x.OutputCostPer1M).HasPrecision(18, 6);

        builder.HasIndex(x => x.ModelId).IsUnique();
    }
}
