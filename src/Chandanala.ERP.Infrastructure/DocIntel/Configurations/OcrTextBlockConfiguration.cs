using Chandanala.ERP.Domain.DocIntel.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chandanala.ERP.Infrastructure.DocIntel.Configurations;

public sealed class OcrTextBlockConfiguration : IEntityTypeConfiguration<OcrTextBlock>
{
    public void Configure(EntityTypeBuilder<OcrTextBlock> builder)
    {
        builder.ToTable("ocr_text_blocks", "docintel");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.OcrRunId).HasColumnName("ocr_run_id").IsRequired();
        builder.Property(x => x.BlockId).HasColumnName("block_id").HasMaxLength(100).IsRequired();
        builder.Property(x => x.Text).IsRequired();
        builder.Property(x => x.Confidence).HasPrecision(18, 4);
        builder.Property(x => x.BlockType).HasMaxLength(60);

        builder.HasIndex(x => new { x.OcrRunId, x.BlockId }).IsUnique();

        builder.HasOne<OcrRun>()
            .WithMany()
            .HasForeignKey(x => x.OcrRunId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
