using Chandanala.ERP.Domain.Finance.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chandanala.ERP.Infrastructure.Persistence.Configurations.Finance;

public sealed class ExpenseEntryConfiguration : IEntityTypeConfiguration<ExpenseEntry>
{
    public void Configure(EntityTypeBuilder<ExpenseEntry> builder)
    {
        builder.ToTable("expense_entries", "finance");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.ExpenseNumber).HasMaxLength(60).IsRequired();
        builder.Property(x => x.Subcategory).HasMaxLength(100);
        builder.Property(x => x.Description).HasMaxLength(500).IsRequired();
        builder.Property(x => x.PaidTo).HasMaxLength(200).IsRequired();
        builder.Property(x => x.BillNumber).HasMaxLength(80);
        builder.Property(x => x.PaymentMode).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.GstTreatment).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.SupplierGstin).HasMaxLength(20);
        builder.Property(x => x.AttachmentPath).HasMaxLength(500);
        builder.Property(x => x.EnteredBy).HasMaxLength(120).IsRequired();
        builder.Property(x => x.ApprovedBy).HasMaxLength(120);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.Remarks).HasMaxLength(500);

        builder.Property(x => x.AmountPaid).HasPrecision(18, 2);
        builder.Property(x => x.GstRatePercent).HasPrecision(18, 2);
        builder.Property(x => x.TaxableAmount).HasPrecision(18, 2);
        builder.Property(x => x.CgstAmount).HasPrecision(18, 2);
        builder.Property(x => x.SgstAmount).HasPrecision(18, 2);
        builder.Property(x => x.IgstAmount).HasPrecision(18, 2);
        builder.Property(x => x.TotalAmount).HasPrecision(18, 2);

        builder.HasIndex(x => x.ExpenseNumber).IsUnique();

        builder.HasOne<ChartOfAccount>()
            .WithMany()
            .HasForeignKey(x => x.ExpenseAccountId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ChartOfAccount>()
            .WithMany()
            .HasForeignKey(x => x.PaymentAccountId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<JournalEntry>()
            .WithMany()
            .HasForeignKey(x => x.JournalEntryId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<RecurringExpenseSchedule>()
            .WithMany()
            .HasForeignKey(x => x.RecurringScheduleId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
