using Chandanala.ERP.Domain.Procurement.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chandanala.ERP.Infrastructure.Persistence.Configurations.Procurement;

public sealed class PurchaseReturnItemConfiguration : IEntityTypeConfiguration<PurchaseReturnItem>
{
    public void Configure(EntityTypeBuilder<PurchaseReturnItem> builder)
    {
        builder.ToTable("purchase_return_items", "procurement");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.BatchNumber).HasMaxLength(80).IsRequired();
        builder.Property(x => x.Quantity).HasPrecision(18, 3).IsRequired();
        builder.Property(x => x.UnitRate).HasPrecision(18, 2).IsRequired();
        builder.Property(x => x.GstAmount).HasPrecision(18, 2).IsRequired();
        builder.Property(x => x.LineTotal).HasPrecision(18, 2).IsRequired();

        builder.HasIndex(x => x.PurchaseReturnId);
        builder.HasIndex(x => x.MedicineId);
        builder.HasIndex(x => x.BatchId);
    }
}
