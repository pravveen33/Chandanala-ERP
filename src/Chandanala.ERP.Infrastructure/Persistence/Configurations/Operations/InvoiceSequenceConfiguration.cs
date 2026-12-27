using Chandanala.ERP.Domain.Operations.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chandanala.ERP.Infrastructure.Persistence.Configurations.Operations;

public sealed class InvoiceSequenceConfiguration : IEntityTypeConfiguration<InvoiceSequence>
{
    public void Configure(EntityTypeBuilder<InvoiceSequence> builder)
    {
        builder.ToTable("invoice_sequences", "operations");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Prefix).HasMaxLength(20).IsRequired();
        builder.Property(x => x.PeriodKey).HasMaxLength(20).IsRequired();
        builder.Property(x => x.NextNumber).IsRequired();

        builder.HasIndex(x => new { x.Prefix, x.PeriodKey }).IsUnique();
    }
}
