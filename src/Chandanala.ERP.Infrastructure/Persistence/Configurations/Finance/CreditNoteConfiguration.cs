using Chandanala.ERP.Domain.Finance.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chandanala.ERP.Infrastructure.Persistence.Configurations.Finance;

public sealed class CreditNoteConfiguration : IEntityTypeConfiguration<CreditNote>
{
    public void Configure(EntityTypeBuilder<CreditNote> builder)
    {
        builder.ToTable("credit_notes", "finance");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.CreditNoteNumber).HasMaxLength(64).IsRequired();
        builder.HasIndex(x => x.CreditNoteNumber).IsUnique();

        builder.Property(x => x.CreditNoteType).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.DocumentCategory).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32).IsRequired();

        builder.Property(x => x.ReferenceInvoiceNumber).HasMaxLength(80);
        builder.Property(x => x.TotalAmount).HasPrecision(18, 2).IsRequired();
        builder.Property(x => x.SettledAmount).HasPrecision(18, 2).IsRequired();
        builder.Property(x => x.Reason).HasMaxLength(500).IsRequired();
        builder.Property(x => x.ApprovedBy).HasMaxLength(120);

        builder.HasIndex(x => x.CustomerId);
        builder.HasIndex(x => x.SupplierId);
        builder.HasIndex(x => x.Status);

        builder.HasMany(x => x.Items)
            .WithOne()
            .HasForeignKey(x => x.CreditNoteId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.Items).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
