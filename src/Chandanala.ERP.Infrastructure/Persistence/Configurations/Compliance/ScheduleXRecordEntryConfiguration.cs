using Chandanala.ERP.Domain.Compliance.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chandanala.ERP.Infrastructure.Persistence.Configurations.Compliance;

public sealed class ScheduleXRecordEntryConfiguration : IEntityTypeConfiguration<ScheduleXRecordEntry>
{
    public void Configure(EntityTypeBuilder<ScheduleXRecordEntry> builder)
    {
        builder.ToTable("schedule_x_records");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.EntryNumber)
            .HasMaxLength(64)
            .IsRequired();
        builder.HasIndex(x => x.EntryNumber)
            .IsUnique();

        builder.Property(x => x.InvoiceNumber)
            .HasMaxLength(64)
            .IsRequired();

        builder.Property(x => x.PrescriptionNumber)
            .HasMaxLength(64)
            .IsRequired();

        builder.Property(x => x.PatientName)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(x => x.PatientAddress)
            .HasMaxLength(500);

        builder.Property(x => x.PrescriberName)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(x => x.PrescriberRegistrationNumber)
            .HasMaxLength(100);

        builder.Property(x => x.MedicineNameSnapshot)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(x => x.BatchNumber)
            .HasMaxLength(64)
            .IsRequired();

        builder.Property(x => x.QuantityDispensed)
            .HasPrecision(18, 4)
            .IsRequired();

        builder.Property(x => x.DuplicateCopyReference)
            .HasMaxLength(500)
            .IsRequired();

        builder.Property(x => x.DuplicateCopySha256)
            .HasMaxLength(64);

        builder.Property(x => x.DispensedByPharmacistName)
            .HasMaxLength(200)
            .IsRequired();

        builder.HasIndex(x => x.RecordedAtUtc);
        builder.HasIndex(x => x.SaleId);
        builder.HasIndex(x => x.PrescriptionId);
        builder.HasIndex(x => x.MedicineId);
        builder.HasIndex(x => x.RetentionUntilDate);
    }
}
