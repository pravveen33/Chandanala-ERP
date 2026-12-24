using Chandanala.ERP.Domain.Finance.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chandanala.ERP.Infrastructure.Persistence.Configurations.Finance;

public sealed class VoucherSequenceConfiguration : IEntityTypeConfiguration<VoucherSequence>
{
    public void Configure(EntityTypeBuilder<VoucherSequence> builder)
    {
        builder.ToTable("voucher_sequences", "finance");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.VoucherType).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.Prefix).HasMaxLength(20).IsRequired();
        builder.Property(x => x.FiscalCode).HasMaxLength(30).IsRequired();
        builder.HasIndex(x => new { x.VoucherType, x.FiscalCode }).IsUnique();
    }
}
