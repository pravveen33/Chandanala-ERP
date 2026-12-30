using Chandanala.ERP.Domain.Operations.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chandanala.ERP.Infrastructure.Persistence.Configurations.Operations;

public sealed class StockTransferConfiguration : IEntityTypeConfiguration<StockTransfer>
{
    public void Configure(EntityTypeBuilder<StockTransfer> builder)
    {
        builder.ToTable("stock_transfers", "operations");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.TransferNumber).HasMaxLength(50).IsRequired();
        builder.Property(x => x.FromLocationId).IsRequired();
        builder.Property(x => x.ToLocationId).IsRequired();
        builder.Property(x => x.Status)
            .HasConversion<string>()
            .HasMaxLength(24)
            .HasDefaultValue(StockTransferStatus.Draft)
            .HasSentinel((StockTransferStatus)(-1))
            .IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(500);

        builder.Property(x => x.RowVersion)
            .HasColumnName("xmin")
            .HasColumnType("xid")
            .ValueGeneratedOnAddOrUpdate()
            .IsConcurrencyToken();

        builder.HasOne<InventoryLocation>()
            .WithMany()
            .HasForeignKey(x => x.FromLocationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<InventoryLocation>()
            .WithMany()
            .HasForeignKey(x => x.ToLocationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.Lines)
            .WithOne()
            .HasForeignKey(l => l.StockTransferId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Navigation(x => x.Lines)
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(x => x.TransferNumber).IsUnique();
        builder.HasIndex(x => new { x.Status, x.FromLocationId });
        builder.HasIndex(x => new { x.Status, x.ToLocationId });
    }
}

public sealed class StockTransferLineConfiguration : IEntityTypeConfiguration<StockTransferLine>
{
    public void Configure(EntityTypeBuilder<StockTransferLine> builder)
    {
        builder.ToTable("stock_transfer_lines", "operations");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.StockTransferId).IsRequired();
        builder.Property(x => x.BatchId).IsRequired();
        builder.Property(x => x.Quantity).IsRequired();
        builder.Property(x => x.ReceivedQuantity).HasDefaultValue(0).IsRequired();

        builder.HasOne<Batch>()
            .WithMany()
            .HasForeignKey(x => x.BatchId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.StockTransferId, x.BatchId }).IsUnique();
        builder.HasIndex(x => x.BatchId);
    }
}
