using Chandanala.ERP.Domain.Finance.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chandanala.ERP.Infrastructure.Persistence.Configurations.Finance;

public sealed class FinancialCommitmentConfiguration : IEntityTypeConfiguration<FinancialCommitment>
{
    public void Configure(EntityTypeBuilder<FinancialCommitment> builder)
    {
        builder.ToTable("financial_commitments", "finance");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.CommitmentCode).HasMaxLength(60).IsRequired();
        builder.Property(x => x.CommitmentType).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.OwnershipScope).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.ReferenceNumber).HasMaxLength(100);
        builder.Property(x => x.ContactName).HasMaxLength(150);
        builder.Property(x => x.ContactPhone).HasMaxLength(30);
        builder.Property(x => x.Address).HasMaxLength(400);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.Remarks).HasMaxLength(500);
        builder.Property(x => x.LoanType).HasConversion<string>().HasMaxLength(30);
        builder.Property(x => x.InterestRatePercent).HasPrecision(6, 3);
        builder.Property(x => x.OutstandingBalance).HasPrecision(18, 2);

        builder.Property(x => x.TotalValue).HasPrecision(18, 2);
        builder.Property(x => x.InstalmentAmount).HasPrecision(18, 2);
        builder.Property(x => x.ExpectedSettlement).HasPrecision(18, 2);
        builder.Property(x => x.ActualSettlement).HasPrecision(18, 2);

        builder.HasIndex(x => x.CommitmentCode).IsUnique();

        builder.HasOne<ChartOfAccount>()
            .WithMany()
            .HasForeignKey(x => x.LinkedAccountId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
