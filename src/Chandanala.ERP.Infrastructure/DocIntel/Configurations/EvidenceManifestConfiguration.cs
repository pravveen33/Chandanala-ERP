using Chandanala.ERP.Domain.DocIntel.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chandanala.ERP.Infrastructure.DocIntel.Configurations;

public sealed class EvidenceManifestConfiguration : IEntityTypeConfiguration<EvidenceManifest>
{
    public void Configure(EntityTypeBuilder<EvidenceManifest> builder)
    {
        builder.ToTable("evidence_manifests", "docintel");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Sha256Hash).HasMaxLength(64).IsRequired();
        builder.Property(x => x.StoragePath).HasMaxLength(500).IsRequired();
        builder.Property(x => x.TargetModule).HasMaxLength(80).IsRequired();
        builder.Property(x => x.ManifestJson).IsRequired();
        builder.Property(x => x.SealedBy).HasMaxLength(120).IsRequired();

        builder.HasIndex(x => x.ProposalId).IsUnique();

        builder.HasOne<DocIntelDocument>()
            .WithMany()
            .HasForeignKey(x => x.DocumentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<DocumentProposal>()
            .WithMany()
            .HasForeignKey(x => x.ProposalId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
