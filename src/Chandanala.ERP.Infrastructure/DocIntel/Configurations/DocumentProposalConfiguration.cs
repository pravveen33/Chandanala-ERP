using Chandanala.ERP.Domain.DocIntel.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chandanala.ERP.Infrastructure.DocIntel.Configurations;

public sealed class DocumentProposalConfiguration : IEntityTypeConfiguration<DocumentProposal>
{
    public void Configure(EntityTypeBuilder<DocumentProposal> builder)
    {
        builder.ToTable("document_proposals", "docintel");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.DocumentType).HasConversion<string>().HasMaxLength(40).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.ProposedPayloadJson).IsRequired();
        builder.Property(x => x.OverallConfidence).HasPrecision(18, 4);
        builder.Property(x => x.ReviewedBy).HasMaxLength(120);
        builder.Property(x => x.RejectionReason).HasMaxLength(500);
        builder.Property(x => x.TargetModule).HasMaxLength(80);

        builder.HasOne<DocIntelDocument>()
            .WithMany()
            .HasForeignKey(x => x.DocumentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<OcrRun>()
            .WithMany()
            .HasForeignKey(x => x.OcrRunId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
