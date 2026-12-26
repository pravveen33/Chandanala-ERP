using Chandanala.ERP.Domain.Operations.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chandanala.ERP.Infrastructure.Persistence.Configurations.Operations;

public sealed class StockAdjustmentConfiguration : IEntityTypeConfiguration<StockAdjustment>
{
    public void Configure(EntityTypeBuilder<StockAdjustment> builder)
    {
        builder.ToTable("stock_adjustments", "operations");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.AdjustmentNumber).HasMaxLength(64).IsRequired();
        builder.HasIndex(x => x.AdjustmentNumber).IsUnique();

        builder.Property(x => x.BatchNumber).HasMaxLength(80).IsRequired();
        builder.Property(x => x.Reason).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.Direction).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.Quantity).HasPrecision(18, 3).IsRequired();
        builder.Property(x => x.Remarks).HasMaxLength(500);
        builder.Property(x => x.ApprovedBy).HasMaxLength(120);

        builder.HasIndex(x => x.BatchId);
        builder.HasIndex(x => x.MedicineId);
        builder.HasIndex(x => x.Status);
    }
}
