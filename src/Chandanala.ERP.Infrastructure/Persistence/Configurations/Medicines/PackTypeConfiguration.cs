using Chandanala.ERP.Domain.Medicines.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace Chandanala.ERP.Infrastructure.Persistence.Configurations.Medicines;

public sealed class PackTypeConfiguration : IEntityTypeConfiguration<PackType>
{
    public void Configure(EntityTypeBuilder<PackType> builder)
    {
        builder.ToTable("PackTypes");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Code)
            .HasMaxLength(50)
            .IsRequired();
        builder.HasIndex(x => x.Code)
            .IsUnique();
        builder.Property(x => x.Name)
            .HasMaxLength(200)
            .IsRequired();
        builder.Property(x => x.Description)
            .HasMaxLength(1000);
        builder.Property(x => x.IsActive)
            .HasDefaultValue(true);
    }
}
