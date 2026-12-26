using Chandanala.ERP.Domain.Operations.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chandanala.ERP.Infrastructure.Persistence.Configurations.Operations;

public sealed class SalesReturnItemConfiguration : IEntityTypeConfiguration<SalesReturnItem>
{
    public void Configure(EntityTypeBuilder<SalesReturnItem> builder)
    {
        builder.ToTable("sales_return_items", "operations");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.BatchNumber).HasMaxLength(80).IsRequired();
        builder.Property(x => x.Quantity).HasPrecision(18, 3).IsRequired();
        builder.Property(x => x.UnitRate).HasPrecision(18, 2).IsRequired();
        builder.Property(x => x.GstAmount).HasPrecision(18, 2).IsRequired();
        builder.Property(x => x.LineTotal).HasPrecision(18, 2).IsRequired();

        builder.HasIndex(x => x.SalesReturnId);
        builder.HasIndex(x => x.MedicineId);
        builder.HasIndex(x => x.BatchId);
    }
}
