using Chandanala.ERP.Domain.Compliance.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chandanala.ERP.Infrastructure.Persistence.Configurations.Compliance;

public sealed class ComplianceAuditEventConfiguration : IEntityTypeConfiguration<ComplianceAuditEvent>
{
    public void Configure(EntityTypeBuilder<ComplianceAuditEvent> builder)
    {
        builder.ToTable("ComplianceAuditEvents");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.ActorRole)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(x => x.Plane)
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(x => x.EntityType)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(x => x.EntityId)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(x => x.Action)
            .HasMaxLength(64)
            .IsRequired();

        builder.Property(x => x.Reason)
            .HasMaxLength(500);

        builder.Property(x => x.EvidenceReference)
            .HasMaxLength(250);

        builder.HasIndex(x => x.OccurredAtUtc);
        builder.HasIndex(x => new { x.EntityType, x.EntityId });
    }
}
