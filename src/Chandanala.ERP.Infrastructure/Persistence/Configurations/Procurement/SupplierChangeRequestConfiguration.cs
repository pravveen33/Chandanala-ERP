using Chandanala.ERP.Domain.Procurement.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace Chandanala.ERP.Infrastructure.Persistence.Configurations.Procurement;

public sealed class SupplierChangeRequestConfiguration : IEntityTypeConfiguration<SupplierChangeRequest>
{
    public void Configure(EntityTypeBuilder<SupplierChangeRequest> builder)
    {
        builder.ToTable("supplier_change_requests", "procurement");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.SupplierCode).HasMaxLength(30).IsRequired();
        builder.Property(x => x.SupplierName).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Gstin).HasMaxLength(15);
        builder.Property(x => x.DrugLicenseNumber).HasMaxLength(100);
        builder.Property(x => x.ContactPerson).HasMaxLength(200);
        builder.Property(x => x.MobileNumber).HasMaxLength(20);
        builder.Property(x => x.Email).HasMaxLength(100);
        builder.Property(x => x.Address).HasMaxLength(500);
        builder.Property(x => x.City).HasMaxLength(100);
        builder.Property(x => x.State).HasMaxLength(100);
        builder.Property(x => x.Pincode).HasMaxLength(10);
        builder.Property(x => x.CreditLimit).HasPrecision(18, 2);
        builder.Property(x => x.ChangedRegulatedFields).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Status).HasMaxLength(20).IsRequired();
        builder.Property(x => x.RequestedBy).HasMaxLength(100).IsRequired();
        builder.Property(x => x.RequestReason).HasMaxLength(500);
        builder.Property(x => x.ReviewedBy).HasMaxLength(100);
        builder.Property(x => x.ReviewNotes).HasMaxLength(500);
        builder.HasOne(x => x.Supplier)
            .WithMany()
            .HasForeignKey(x => x.SupplierId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
