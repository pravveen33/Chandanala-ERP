using Chandanala.ERP.Domain.Medicines.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace Chandanala.ERP.Infrastructure.Persistence.Configurations;

public sealed class ManufacturerConfiguration : IEntityTypeConfiguration<Manufacturer>
{
    public void Configure(EntityTypeBuilder<Manufacturer> builder)
    {
        builder.ToTable("Manufacturer");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .ValueGeneratedNever();
        builder.Property(x => x.Code)
            .HasMaxLength(50);
        builder.Property(x => x.Name)
            .HasMaxLength(200)
            .IsRequired();
        builder.Property(x => x.ShortName)
            .HasMaxLength(100);
        builder.Property(x => x.LicenseNumber)
            .HasMaxLength(50);
        builder.Property(x => x.GSTNumber)
            .HasMaxLength(15);
        builder.Property(x => x.City)
            .HasMaxLength(100);
        builder.Property(x => x.State)
            .HasMaxLength(100);
        builder.Property(x => x.Pincode)
            .HasMaxLength(10);
        builder.Property(x => x.IsActive)
            .HasDefaultValue(true);
    }
}