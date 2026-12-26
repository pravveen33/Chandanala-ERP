using Chandanala.ERP.Domain.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chandanala.ERP.Infrastructure.Persistence.Configurations.Core;

public sealed class ModuleToggleConfiguration : IEntityTypeConfiguration<ModuleToggle>
{
    public void Configure(EntityTypeBuilder<ModuleToggle> builder)
    {
        builder.ToTable("module_toggles", "core");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.ModuleKey).HasMaxLength(100).IsRequired();
        builder.HasIndex(x => x.ModuleKey).IsUnique();

        builder.Property(x => x.DisplayName).HasMaxLength(160).IsRequired();
        builder.Property(x => x.Tier).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.IsEnabled).IsRequired();
        builder.Property(x => x.DependsOnKeys).HasMaxLength(500).IsRequired();
        builder.Property(x => x.Reason).HasMaxLength(500);
        builder.Property(x => x.ChangedBy).HasMaxLength(120);
        builder.Property(x => x.ApprovedBy).HasMaxLength(120);
        builder.Property(x => x.Version).IsRequired();
        builder.Property(x => x.EffectiveFromUtc).IsRequired();
        builder.Property(x => x.UpdatedAtUtc).IsRequired();

        builder.Property(x => x.RowVersion)
            .HasColumnName("xmin")
            .HasColumnType("xid")
            .ValueGeneratedOnAddOrUpdate()
            .IsConcurrencyToken();

        builder.HasData(ModuleToggleCatalog.CreateDefaults());
    }
}
