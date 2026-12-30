using Chandanala.ERP.Domain.Compliance.Enums;
using Chandanala.ERP.Domain.Medicines.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace Chandanala.ERP.Infrastructure.Persistence.Configurations;

public sealed class MedicineConfiguration : IEntityTypeConfiguration<Medicine>
{
    public void Configure(EntityTypeBuilder<Medicine> builder)
    {
        builder.ToTable("Medicines");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.MedicineCode)
            .HasMaxLength(50)
            .IsRequired();
        builder.HasIndex(x => x.MedicineCode)
            .IsUnique();
        builder.Property(x => x.Barcode)
            .HasMaxLength(20);
        builder.HasIndex(x => x.Barcode)
            .IsUnique()
            .HasFilter("\"Barcode\" IS NOT NULL AND \"Barcode\" <> ''");
        builder.Property(x => x.BrandName)
            .HasMaxLength(200)
            .IsRequired();
        builder.Property(x => x.GenericName)
            .HasMaxLength(200)
            .IsRequired();
        builder.Property(x => x.Strength)
            .HasMaxLength(100);
        builder.Property(x => x.Composition)
            .HasMaxLength(500);
        builder.Property(x => x.Division)
            .HasMaxLength(100);
        builder.Property(x => x.WholesalePrice)
            .HasPrecision(18, 2);
        builder.Property(x => x.Status)
            .HasConversion<string>()
            .HasMaxLength(20)
            .HasDefaultValue(ProductStatus.Active)
            .HasSentinel((ProductStatus)(-1))
            .IsRequired();
        builder.Property(x => x.HsnCode)
            .HasMaxLength(20);
        builder.Property(x => x.GstPercent)
            .HasPrecision(5, 2);
        builder.Property(x => x.Remarks)
            .HasMaxLength(500);
        builder.Property(x => x.ControlledDrugClassification)
            .HasConversion<string>()
            .HasMaxLength(32)
            .HasDefaultValue(ControlledSubstanceType.None)
            .IsRequired();
        builder.Property(x => x.PharmacistValidationRequired)
            .HasDefaultValue(false)
            .IsRequired();
        builder.Property(x => x.AllowRetailSale)
            .HasDefaultValue(true)
            .HasSentinel(true)
            .IsRequired();
        builder.Property(x => x.AllowDistributionSale)
            .HasDefaultValue(true)
            .HasSentinel(true)
            .IsRequired();
        builder.Property(x => x.ApplicableLicenceRequirements)
            .HasMaxLength(200);
        builder.Property(x => x.DispensingRestrictions)
            .HasMaxLength(500);
        builder.Property(x => x.RegulatoryReference)
            .HasMaxLength(200);
        builder.Property(x => x.ClassificationVerificationStatus)
            .HasConversion<string>()
            .HasMaxLength(32)
            .HasDefaultValue(RuleApprovalStatus.Draft)
            .IsRequired();
        builder.HasMany(x => x.Batches)
            .WithOne()
            .HasForeignKey(x => x.MedicineId);
        builder.Navigation(x => x.Batches)
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
