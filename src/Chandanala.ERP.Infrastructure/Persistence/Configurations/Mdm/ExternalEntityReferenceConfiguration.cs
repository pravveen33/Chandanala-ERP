using Chandanala.ERP.Domain.Mdm;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chandanala.ERP.Infrastructure.Persistence.Configurations.Mdm;

public sealed class ExternalEntityReferenceConfiguration : IEntityTypeConfiguration<ExternalEntityReference>
{
    public void Configure(EntityTypeBuilder<ExternalEntityReference> builder)
    {
        builder.ToTable("external_entity_references", "core");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.SourceSystem).HasMaxLength(50).IsRequired();
        builder.Property(x => x.EntityType)
            .HasConversion<string>()
            .HasMaxLength(40)
            .IsRequired();
        builder.Property(x => x.ExternalId).HasMaxLength(120).IsRequired();
        builder.Property(x => x.CanonicalEntityId).IsRequired();
        builder.Property(x => x.SourceFiscalYear).HasMaxLength(20).IsRequired();
        builder.Property(x => x.SourceSha256).HasMaxLength(64).IsRequired();
        builder.Property(x => x.Status)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();
        builder.Property(x => x.CreatedAtUtc).IsRequired();

        builder.Property(x => x.RowVersion)
            .HasColumnName("xmin")
            .HasColumnType("xid")
            .ValueGeneratedOnAddOrUpdate()
            .IsConcurrencyToken();

        builder.HasIndex(x => new { x.SourceSystem, x.EntityType, x.ExternalId })
            .IsUnique();
    }
}
