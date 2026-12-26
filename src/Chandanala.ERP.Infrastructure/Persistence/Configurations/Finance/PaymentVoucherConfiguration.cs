using Chandanala.ERP.Domain.Finance.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chandanala.ERP.Infrastructure.Persistence.Configurations.Finance;

public sealed class PaymentVoucherConfiguration : IEntityTypeConfiguration<PaymentVoucher>
{
    public void Configure(EntityTypeBuilder<PaymentVoucher> builder)
    {
        builder.ToTable("payment_vouchers", "finance");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.VoucherNumber).HasMaxLength(64).IsRequired();
        builder.HasIndex(x => x.VoucherNumber).IsUnique();

        builder.Property(x => x.PaymentMode).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.ReferenceNumber).HasMaxLength(80);
        builder.Property(x => x.TotalAmount).HasPrecision(18, 2).IsRequired();
        builder.Property(x => x.AllocatedAmount).HasPrecision(18, 2).IsRequired();
        builder.Ignore(x => x.UnallocatedAmount);
        builder.Property(x => x.Remarks).HasMaxLength(500);
        builder.Property(x => x.ApprovedBy).HasMaxLength(120);
        builder.Property(x => x.SettledBy).HasMaxLength(120);

        builder.HasIndex(x => x.SupplierId);
        builder.HasIndex(x => x.PaymentDate);
        builder.HasIndex(x => x.Status);

        builder.HasMany(x => x.Allocations)
            .WithOne()
            .HasForeignKey(x => x.PaymentVoucherId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.Allocations).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
