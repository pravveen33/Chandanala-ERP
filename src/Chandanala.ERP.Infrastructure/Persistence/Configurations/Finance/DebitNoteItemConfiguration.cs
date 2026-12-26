using Chandanala.ERP.Domain.Finance.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chandanala.ERP.Infrastructure.Persistence.Configurations.Finance;

public sealed class DebitNoteItemConfiguration : IEntityTypeConfiguration<DebitNoteItem>
{
    public void Configure(EntityTypeBuilder<DebitNoteItem> builder)
    {
        builder.ToTable("debit_note_items", "finance");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.BatchNumber).HasMaxLength(80);
        builder.Property(x => x.Quantity).HasPrecision(18, 3).IsRequired();
        builder.Property(x => x.UnitRate).HasPrecision(18, 2).IsRequired();
        builder.Property(x => x.GstAmount).HasPrecision(18, 2).IsRequired();
        builder.Property(x => x.LineTotal).HasPrecision(18, 2).IsRequired();

        builder.HasIndex(x => x.DebitNoteId);
        builder.HasIndex(x => x.MedicineId);
    }
}
