using ChandanalaCore.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chandanala.ERP.Infrastructure.Persistence.Configurations.Inventory;

public sealed class StockLedgerEntryConfiguration : IEntityTypeConfiguration<StockLedgerEntry>
{
    public void Configure(EntityTypeBuilder<StockLedgerEntry> builder)
    {
        builder.ToTable("stock_ledger_entries", "operations");
        builder.HasKey(x => x.EntryId);

        builder.Property(x => x.ProductId).IsRequired();
        builder.Property(x => x.BatchNumber).HasMaxLength(60).IsRequired();
        builder.Property(x => x.ExpiryDate).IsRequired();
        builder.Property(x => x.TabletsPerStrip).IsRequired();
        builder.Property(x => x.DeltaTablets).IsRequired();
        builder.Property(x => x.Type)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();
        builder.Property(x => x.ReferenceDocNo).HasMaxLength(80).IsRequired();
        builder.Property(x => x.CreatedAtUtc).IsRequired();

        builder.Property(x => x.RowVersion)
            .HasColumnName("xmin")
            .HasColumnType("xid")
            .ValueGeneratedOnAddOrUpdate()
            .IsConcurrencyToken();

        builder.OwnsOne(x => x.ComplianceSnapshot, snap =>
        {
            snap.Property(p => p.HsnCode).HasColumnName("SnapshotHsnCode").HasMaxLength(20);
            snap.Property(p => p.ScheduleCategory).HasColumnName("SnapshotScheduleCategory").HasMaxLength(32);
            snap.Property(p => p.StorageType).HasColumnName("SnapshotStorageType").HasMaxLength(64);
            snap.Property(p => p.RequiresPrescription).HasColumnName("SnapshotRequiresPrescription");
            snap.Property(p => p.IndexSource).HasColumnName("SnapshotIndexSource").HasMaxLength(64);
        });

        builder.HasIndex(x => new { x.ProductId, x.BatchNumber, x.CreatedAtUtc });
    }
}
