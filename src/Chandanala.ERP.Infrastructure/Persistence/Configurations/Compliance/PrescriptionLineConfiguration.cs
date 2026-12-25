using Chandanala.ERP.Domain.Compliance.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chandanala.ERP.Infrastructure.Persistence.Configurations.Compliance;

public sealed class PrescriptionLineConfiguration : IEntityTypeConfiguration<PrescriptionLine>
{
    public void Configure(EntityTypeBuilder<PrescriptionLine> builder)
    {
        builder.ToTable("PrescriptionLines");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.MedicineNameSnapshot)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(x => x.StrengthSnapshot)
            .HasMaxLength(100);

        builder.Property(x => x.DosageInstructions)
            .HasMaxLength(500);

        builder.Property(x => x.QuantityPrescribed)
            .HasPrecision(18, 3)
            .IsRequired();

        builder.Property(x => x.QuantityDispensed)
            .HasPrecision(18, 3)
            .IsRequired();

        builder.Ignore(x => x.RemainingQuantity);

        builder.HasIndex(x => x.PrescriptionId);
        builder.HasIndex(x => x.MedicineId);
    }
}
