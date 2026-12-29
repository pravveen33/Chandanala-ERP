using Chandanala.ERP.Domain.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chandanala.ERP.Infrastructure.Persistence.Configurations.Core;

public sealed class OrganizationProfileConfiguration : IEntityTypeConfiguration<OrganizationProfile>
{
    public void Configure(EntityTypeBuilder<OrganizationProfile> builder)
    {
        builder.ToTable("organization_profiles", "core");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.OwnerUserId).IsRequired();
        builder.Property(x => x.BusinessName).HasMaxLength(200).IsRequired();
        builder.Property(x => x.BusinessType)
            .HasConversion<string>()
            .HasMaxLength(40)
            .IsRequired();
        builder.Property(x => x.OwnerFullName).HasMaxLength(150).IsRequired();
        builder.Property(x => x.MobileNumber).HasMaxLength(20).IsRequired();
        builder.Property(x => x.Email).HasMaxLength(180).IsRequired();
        builder.Property(x => x.DrugLicenceNo20B).HasMaxLength(100);
        builder.Property(x => x.DrugLicenceNo21B).HasMaxLength(100);
        builder.Property(x => x.Gstin).HasMaxLength(15);
        builder.Property(x => x.PanNumber).HasMaxLength(10);
        builder.Property(x => x.FssaiNumber).HasMaxLength(20);
        builder.Property(x => x.RegisteredPharmacistName).HasMaxLength(150);
        builder.Property(x => x.PharmacistRegistrationNo).HasMaxLength(80);
        builder.Property(x => x.AddressLine1).HasMaxLength(250).IsRequired();
        builder.Property(x => x.City).HasMaxLength(100).IsRequired();
        builder.Property(x => x.State).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Pincode).HasMaxLength(12).IsRequired();
        builder.Property(x => x.CreatedAtUtc).IsRequired();

        builder.Property(x => x.RowVersion)
            .HasColumnName("xmin")
            .HasColumnType("xid")
            .ValueGeneratedOnAddOrUpdate()
            .IsConcurrencyToken();

        builder.HasIndex(x => x.OwnerUserId).IsUnique();
        builder.HasIndex(x => x.Gstin)
            .IsUnique()
            .HasFilter("\"Gstin\" IS NOT NULL AND \"Gstin\" <> ''");
    }
}
