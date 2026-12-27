using Chandanala.ERP.Domain.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chandanala.ERP.Infrastructure.Persistence.Configurations.Core;

public sealed class PrintConfigurationConfiguration : IEntityTypeConfiguration<PrintConfiguration>
{
    public void Configure(EntityTypeBuilder<PrintConfiguration> builder)
    {
        builder.ToTable("print_configurations", "core");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.ProfileType).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.PaperSize).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.Orientation).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.FontScale).HasConversion<string>().HasMaxLength(20).IsRequired();

        builder.Property(x => x.MarginTopMm).HasPrecision(6, 2);
        builder.Property(x => x.MarginRightMm).HasPrecision(6, 2);
        builder.Property(x => x.MarginBottomMm).HasPrecision(6, 2);
        builder.Property(x => x.MarginLeftMm).HasPrecision(6, 2);

        builder.Property(x => x.DuplicateWatermarkText).HasMaxLength(40).IsRequired();
        builder.Property(x => x.HeaderText).HasMaxLength(200);
        builder.Property(x => x.FooterText).HasMaxLength(200);
        builder.Property(x => x.CustomTerms).HasMaxLength(1000);

        builder.HasIndex(x => x.ProfileType).IsUnique();

        builder.HasOne<PrinterProfile>()
            .WithMany()
            .HasForeignKey(x => x.DefaultPrinterProfileId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
