using Chandanala.ERP.Domain.Finance.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chandanala.ERP.Infrastructure.Persistence.Configurations.Finance;

public sealed class CommitmentPaymentConfiguration : IEntityTypeConfiguration<CommitmentPayment>
{
    public void Configure(EntityTypeBuilder<CommitmentPayment> builder)
    {
        builder.ToTable("commitment_payments", "finance");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.PaymentMode).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.TransactionRef).HasMaxLength(120);
        builder.Property(x => x.ReceiptNumber).HasMaxLength(80);
        builder.Property(x => x.CollectionPerson).HasMaxLength(120);
        builder.Property(x => x.AttachmentPath).HasMaxLength(500);
        builder.Property(x => x.Remarks).HasMaxLength(500);
        builder.Property(x => x.ConfirmedBy).HasMaxLength(120);

        builder.Property(x => x.Amount).HasPrecision(18, 2);

        builder.HasOne<CommitmentInstalment>()
            .WithMany()
            .HasForeignKey(x => x.InstalmentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<JournalEntry>()
            .WithMany()
            .HasForeignKey(x => x.JournalEntryId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
