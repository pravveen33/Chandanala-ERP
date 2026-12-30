using Chandanala.ERP.Domain.Operations.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chandanala.ERP.Infrastructure.Persistence.Configurations.Operations;

public sealed class StockCountConfiguration : IEntityTypeConfiguration<StockCount>
{
    public void Configure(EntityTypeBuilder<StockCount> builder)
    {
        builder.ToTable("stock_counts", "operations");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.CountNumber).HasMaxLength(50).IsRequired();
        builder.Property(x => x.LocationId).IsRequired();
        builder.Property(x => x.Status)
            .HasConversion<string>()
            .HasMaxLength(24)
            .HasDefaultValue(StockCountStatus.Draft)
            .HasSentinel((StockCountStatus)(-1))
            .IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(500);

        builder.Property(x => x.RowVersion)
            .HasColumnName("xmin")
            .HasColumnType("xid")
            .ValueGeneratedOnAddOrUpdate()
            .IsConcurrencyToken();

        builder.HasOne<InventoryLocation>()
            .WithMany()
            .HasForeignKey(x => x.LocationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.Items)
            .WithOne()
            .HasForeignKey(i => i.StockCountId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Navigation(x => x.Items)
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(x => x.CountNumber).IsUnique();
        builder.HasIndex(x => new { x.Status, x.LocationId });
    }
}

public sealed class StockCountItemConfiguration : IEntityTypeConfiguration<StockCountItem>
{
    public void Configure(EntityTypeBuilder<StockCountItem> builder)
    {
        builder.ToTable("stock_count_items", "operations");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.StockCountId).IsRequired();
        builder.Property(x => x.BatchId).IsRequired();
        builder.Property(x => x.SystemQuantity).IsRequired();
        builder.Property(x => x.CountedQuantity).IsRequired();
        builder.Ignore(x => x.VarianceQuantity);

        builder.HasOne<Batch>()
            .WithMany()
            .HasForeignKey(x => x.BatchId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.StockCountId, x.BatchId }).IsUnique();
        builder.HasIndex(x => x.BatchId);
    }
}
