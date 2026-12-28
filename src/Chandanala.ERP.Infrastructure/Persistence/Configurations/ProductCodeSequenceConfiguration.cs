using Chandanala.ERP.Domain.Medicines.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chandanala.ERP.Infrastructure.Persistence.Configurations;

public sealed class ProductCodeSequenceConfiguration : IEntityTypeConfiguration<ProductCodeSequence>
{
    public void Configure(EntityTypeBuilder<ProductCodeSequence> builder)
    {
        builder.ToTable("product_code_sequences", "catalog");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Prefix).HasMaxLength(20).IsRequired();
        builder.Property(x => x.NextNumber).IsRequired();

        builder.HasIndex(x => x.Prefix).IsUnique();
    }
}
