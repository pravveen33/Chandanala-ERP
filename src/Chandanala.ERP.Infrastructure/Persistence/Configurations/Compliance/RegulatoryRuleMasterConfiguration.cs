using Chandanala.ERP.Domain.Compliance.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chandanala.ERP.Infrastructure.Persistence.Configurations.Compliance;

public sealed class RegulatoryRuleMasterConfiguration : IEntityTypeConfiguration<RegulatoryRuleMaster>
{
    public void Configure(EntityTypeBuilder<RegulatoryRuleMaster> builder)
    {
        builder.ToTable("RegulatoryRules");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.RuleCode)
            .HasMaxLength(64)
            .IsRequired();
        builder.HasIndex(x => x.RuleCode)
            .IsUnique();

        builder.Property(x => x.LegalReference)
            .HasMaxLength(250)
            .IsRequired();

        builder.Property(x => x.SourceDocument)
            .HasMaxLength(250)
            .IsRequired();

        builder.Property(x => x.AmendmentHistory)
            .HasMaxLength(2000);

        builder.Property(x => x.ScheduleType)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(x => x.ControlledSubstanceType)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(x => x.ApprovalStatus)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();
    }
}
