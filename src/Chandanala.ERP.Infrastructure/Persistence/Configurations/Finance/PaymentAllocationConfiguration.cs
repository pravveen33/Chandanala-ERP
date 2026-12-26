using Chandanala.ERP.Domain.Finance.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chandanala.ERP.Infrastructure.Persistence.Configurations.Finance;

public sealed class PaymentAllocationConfiguration : IEntityTypeConfiguration<PaymentAllocation>
{
    public void Configure(EntityTypeBuilder<PaymentAllocation> builder)
    {
        builder.ToTable("payment_allocations", "finance");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.TargetType).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.TargetReferenceNumber).HasMaxLength(80);
        builder.Property(x => x.AllocatedAmount).HasPrecision(18, 2).IsRequired();

        builder.HasIndex(x => x.PaymentVoucherId);
        builder.HasIndex(x => new { x.TargetType, x.TargetId });
    }
}
