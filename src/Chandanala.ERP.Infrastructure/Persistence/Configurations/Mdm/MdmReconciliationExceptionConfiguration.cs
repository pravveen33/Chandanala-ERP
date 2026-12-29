using Chandanala.ERP.Domain.Mdm;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chandanala.ERP.Infrastructure.Persistence.Configurations.Mdm;

public sealed class MdmReconciliationExceptionConfiguration : IEntityTypeConfiguration<MdmReconciliationException>
{
    public void Configure(EntityTypeBuilder<MdmReconciliationException> builder)
    {
        builder.ToTable("reconciliation_exceptions", "mdm");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.BatchId).HasMaxLength(100).IsRequired();
        builder.Property(x => x.SourceFiscalYear).HasMaxLength(20).IsRequired();
        builder.Property(x => x.SourceFile).HasMaxLength(255).IsRequired();
        builder.Property(x => x.EntityType)
            .HasConversion<string>()
            .HasMaxLength(40)
            .IsRequired();
        builder.Property(x => x.NormalizedKey).HasMaxLength(512).IsRequired();
        builder.Property(x => x.ExceptionCode).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
        builder.Property(x => x.Severity).HasMaxLength(32).IsRequired();
        builder.Property(x => x.Status)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();
        builder.Property(x => x.RecordedAtUtc).IsRequired();

        builder.Property(x => x.RowVersion)
            .HasColumnName("xmin")
            .HasColumnType("xid")
            .ValueGeneratedOnAddOrUpdate()
            .IsConcurrencyToken();

        // Deterministic idempotent UNIQUE composite constraint matching InMemoryMdmIngestionStateStore
        builder.HasIndex(x => new
        {
            x.BatchId,
            x.SourceFiscalYear,
            x.SourceFile,
            x.EntityType,
            x.NormalizedKey,
            x.ExceptionCode
        })
        .IsUnique()
        .HasDatabaseName("UX_reconciliation_exceptions_natural_key");

        // Supporting read indexes for exception review queries
        builder.HasIndex(x => new { x.SourceFiscalYear, x.ExceptionCode, x.Severity })
            .HasDatabaseName("IX_reconciliation_exceptions_fy_code_severity");

        builder.HasIndex(x => new { x.BatchId, x.RecordedAtUtc })
            .HasDatabaseName("IX_reconciliation_exceptions_batch_recorded");
    }
}
