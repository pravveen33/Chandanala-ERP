using Chandanala.ERP.Domain.Operations.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chandanala.ERP.Infrastructure.Persistence.Configurations.Operations;

public sealed class SalePaymentConfiguration : IEntityTypeConfiguration<SalePayment>
{
    public void Configure(EntityTypeBuilder<SalePayment> builder)
    {
        builder.ToTable("sale_payments", "operations");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(x => x.SaleId)
            .HasColumnName("sale_id")
            .IsRequired();

        builder.Property(x => x.TenderMode)
            .HasColumnName("tender_mode")
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(x => x.Amount)
            .HasColumnName("amount")
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(x => x.TenderedAmount)
            .HasColumnName("tendered_amount")
            .HasPrecision(18, 2);

        builder.Property(x => x.ChangeReturned)
            .HasColumnName("change_returned")
            .HasPrecision(18, 2)
            .HasDefaultValue(0m)
            .IsRequired();

        builder.Property(x => x.ReferenceNo)
            .HasColumnName("reference_no")
            .HasMaxLength(100);

        builder.Property(x => x.CreatedUtc)
            .HasColumnName("created_utc")
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.HasOne<Sale>()
            .WithMany()
            .HasForeignKey(x => x.SaleId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
