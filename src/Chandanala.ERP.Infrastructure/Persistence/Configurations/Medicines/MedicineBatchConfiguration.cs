using Chandanala.ERP.Domain.Medicines.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace Chandanala.ERP.Infrastructure.Persistence.Configurations.Medicines;

public sealed class MedicineBatchConfiguration : IEntityTypeConfiguration<MedicineBatch>
{
    public void Configure(EntityTypeBuilder<MedicineBatch> builder)
    {
        builder.ToTable("MedicineBatch");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.BatchNumber)
            .HasMaxLength(50)
            .IsRequired();
        builder.HasIndex(x => new { x.MedicineId, x.BatchNumber })
            .IsUnique();
        builder.Property(x => x.PurchasePrice)
            .HasPrecision(18, 2);
        builder.Property(x => x.SellingPrice)
            .HasPrecision(18, 2);
        builder.Property(x => x.Mrp)
            .HasPrecision(18, 2);
    }
}
