using Chandanala.ERP.Domain.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chandanala.ERP.Infrastructure.Persistence.Configurations.Core;

public sealed class PrinterProfileConfiguration : IEntityTypeConfiguration<PrinterProfile>
{
    public void Configure(EntityTypeBuilder<PrinterProfile> builder)
    {
        builder.ToTable("printer_profiles", "core");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name).HasMaxLength(150).IsRequired();
        builder.Property(x => x.Category).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.LocationRole).HasMaxLength(100).IsRequired();
        builder.Property(x => x.ConnectionType).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.PaperSize).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.PrintQuality).HasMaxLength(40).IsRequired();
        builder.Property(x => x.LastTestStatus).HasMaxLength(150);

        builder.HasIndex(x => x.Name).IsUnique();
    }
}
