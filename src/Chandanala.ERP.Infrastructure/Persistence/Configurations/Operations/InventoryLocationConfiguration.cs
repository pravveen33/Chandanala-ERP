using Chandanala.ERP.Domain.Operations.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chandanala.ERP.Infrastructure.Persistence.Configurations.Operations;

public sealed class InventoryLocationConfiguration : IEntityTypeConfiguration<InventoryLocation>
{
    public void Configure(EntityTypeBuilder<InventoryLocation> builder)
    {
        builder.ToTable("inventory_locations", "operations");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Code)
            .HasMaxLength(50)
            .IsRequired();
        builder.Property(x => x.Name)
            .HasMaxLength(150)
            .IsRequired();
        builder.Property(x => x.LocationType)
            .HasConversion<string>()
            .HasMaxLength(24)
            .IsRequired();
        builder.Property(x => x.IsRetailSellable)
            .HasDefaultValue(false)
            .HasSentinel(false)
            .IsRequired();
        builder.Property(x => x.IsActive)
            .HasDefaultValue(true)
            .HasSentinel(false)
            .IsRequired();
        builder.Property(x => x.RowVersion)
            .HasColumnName("xmin")
            .HasColumnType("xid")
            .ValueGeneratedOnAddOrUpdate()
            .IsConcurrencyToken();

        builder.HasOne<InventoryLocation>()
            .WithMany()
            .HasForeignKey(x => x.ParentLocationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.Code).IsUnique();
        builder.HasIndex(x => x.ParentLocationId);
        builder.HasIndex(x => new { x.LocationType, x.IsRetailSellable, x.IsActive });
    }
}
