using Chandanala.ERP.Domain.DocIntel.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chandanala.ERP.Infrastructure.DocIntel.Configurations;

public sealed class FieldCorrectionConfiguration : IEntityTypeConfiguration<FieldCorrection>
{
    public void Configure(EntityTypeBuilder<FieldCorrection> builder)
    {
        builder.ToTable("field_corrections", "docintel");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.FieldName).HasMaxLength(120).IsRequired();
        builder.Property(x => x.OriginalValue).HasMaxLength(1000);
        builder.Property(x => x.CorrectedValue).HasMaxLength(1000);
        builder.Property(x => x.ValidationStatus).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.CorrectedBy).HasMaxLength(120).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(500);

        builder.HasOne<DocumentProposal>()
            .WithMany()
            .HasForeignKey(x => x.ProposalId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
