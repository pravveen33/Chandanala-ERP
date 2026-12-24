using Chandanala.ERP.Domain.Finance.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chandanala.ERP.Infrastructure.Persistence.Configurations.Finance;

public sealed class CommitmentInstalmentConfiguration : IEntityTypeConfiguration<CommitmentInstalment>
{
    public void Configure(EntityTypeBuilder<CommitmentInstalment> builder)
    {
        builder.ToTable("commitment_instalments", "finance");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.PeriodLabel).HasMaxLength(40).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.Remarks).HasMaxLength(500);

        builder.Property(x => x.AmountDue).HasPrecision(18, 2);
        builder.Property(x => x.PaidAmount).HasPrecision(18, 2);

        builder.HasIndex(x => new { x.CommitmentId, x.PeriodLabel }).IsUnique();

        builder.HasOne<FinancialCommitment>()
            .WithMany()
            .HasForeignKey(x => x.CommitmentId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
