using Chandanala.ERP.Domain.Compliance.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chandanala.ERP.Infrastructure.Persistence.Configurations.Compliance;

public sealed class PrescriptionConfiguration : IEntityTypeConfiguration<Prescription>
{
    public void Configure(EntityTypeBuilder<Prescription> builder)
    {
        builder.ToTable("Prescriptions");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.PrescriptionNumber)
            .HasMaxLength(64)
            .IsRequired();
        builder.HasIndex(x => x.PrescriptionNumber)
            .IsUnique();

        builder.Property(x => x.PatientName)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(x => x.PatientPhone)
            .HasMaxLength(32);

        builder.Property(x => x.PatientIdentifier)
            .HasMaxLength(100);

        builder.Property(x => x.PrescriberName)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(x => x.PrescriberRegistrationNumber)
            .HasMaxLength(100);

        builder.Property(x => x.PrescriberAddress)
            .HasMaxLength(500);

        builder.Property(x => x.DocumentReference)
            .HasMaxLength(500);

        builder.Property(x => x.DocumentSha256)
            .HasMaxLength(64);

        builder.Property(x => x.RejectionReason)
            .HasMaxLength(500);

        builder.Property(x => x.Status)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.HasMany(x => x.Lines)
            .WithOne()
            .HasForeignKey(x => x.PrescriptionId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
