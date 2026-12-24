using Chandanala.ERP.Domain.DocIntel.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chandanala.ERP.Infrastructure.DocIntel.Configurations;

public sealed class OcrRunConfiguration : IEntityTypeConfiguration<OcrRun>
{
    public void Configure(EntityTypeBuilder<OcrRun> builder)
    {
        builder.ToTable("ocr_runs", "docintel");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.ProviderName).HasMaxLength(80).IsRequired();
        builder.Property(x => x.ProviderModel).HasMaxLength(120);
        builder.Property(x => x.Status).HasMaxLength(30).IsRequired();
        builder.Property(x => x.AverageConfidence).HasPrecision(18, 4);
        builder.Property(x => x.ErrorMessage).HasMaxLength(500);

        builder.HasIndex(x => new { x.DocumentId, x.RunNumber }).IsUnique();

        builder.HasOne<DocIntelDocument>()
            .WithMany()
            .HasForeignKey(x => x.DocumentId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
