using Chandanala.ERP.Domain.Finance.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chandanala.ERP.Infrastructure.Persistence.Configurations.Finance;

public sealed class JournalEntryConfiguration : IEntityTypeConfiguration<JournalEntry>
{
    public void Configure(EntityTypeBuilder<JournalEntry> builder)
    {
        builder.ToTable("journal_entries", "finance");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.VoucherNumber).HasMaxLength(60).IsRequired();
        builder.Property(x => x.SourceModule).HasMaxLength(60).IsRequired();
        builder.Property(x => x.Narration).HasMaxLength(500).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.PostedBy).HasMaxLength(120);
        builder.HasIndex(x => x.VoucherNumber).IsUnique();

        builder.HasMany(x => x.Lines)
            .WithOne()
            .HasForeignKey(l => l.JournalEntryId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
