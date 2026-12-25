using Chandanala.ERP.Domain.AiFabric.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chandanala.ERP.Infrastructure.AiFabric.Configurations;

public sealed class AiBudgetPolicyConfiguration : IEntityTypeConfiguration<AiBudgetPolicy>
{
    public void Configure(EntityTypeBuilder<AiBudgetPolicy> builder)
    {
        builder.ToTable("ai_budget_policies", "aifabric");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.ScopeType).HasColumnName("scope_type").HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.ScopeKey).HasColumnName("scope_key").HasMaxLength(120).IsRequired();
        builder.Property(x => x.MaxCostUsd).HasPrecision(18, 6);
        builder.Property(x => x.ActionOnExceed).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.IsActive).HasColumnName("is_active").IsRequired();

        builder.HasIndex(x => new { x.ScopeType, x.ScopeKey, x.IsActive });
    }
}
