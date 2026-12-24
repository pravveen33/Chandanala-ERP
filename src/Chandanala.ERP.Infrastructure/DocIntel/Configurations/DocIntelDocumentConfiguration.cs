using Chandanala.ERP.Domain.DocIntel.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chandanala.ERP.Infrastructure.DocIntel.Configurations;

public sealed class DocIntelDocumentConfiguration : IEntityTypeConfiguration<DocIntelDocument>
{
    public void Configure(EntityTypeBuilder<DocIntelDocument> builder)
    {
        builder.ToTable("documents", "docintel");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.DocumentCode).HasMaxLength(60).IsRequired();
        builder.Property(x => x.DocumentType).HasConversion<string>().HasMaxLength(40).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.OriginalFileName).HasMaxLength(260).IsRequired();
        builder.Property(x => x.ContentType).HasMaxLength(120).IsRequired();
        builder.Property(x => x.StoragePath).HasMaxLength(500).IsRequired();
        builder.Property(x => x.Sha256Hash).HasColumnName("sha256_hash").HasMaxLength(64).IsRequired();
        builder.Property(x => x.BusinessDuplicateKey).HasColumnName("business_duplicate_key").HasMaxLength(160);
        builder.Property(x => x.SourceChannel).HasMaxLength(60);
        builder.Property(x => x.UploadedBy).HasMaxLength(120).IsRequired();
        builder.Property(x => x.Remarks).HasMaxLength(500);

        builder.HasIndex(x => x.DocumentCode).IsUnique();
        builder.HasIndex(x => x.Sha256Hash).IsUnique();
        builder.HasIndex(x => x.BusinessDuplicateKey);
    }
}
