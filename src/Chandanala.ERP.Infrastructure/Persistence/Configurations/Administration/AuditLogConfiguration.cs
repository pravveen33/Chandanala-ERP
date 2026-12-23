using Chandanala.ERP.Domain.Administration.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace Chandanala.ERP.Infrastructure.Persistence.Configurations.Administration;

public sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("AuditLogs");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Module)
            .HasMaxLength(100)
            .IsRequired();
        builder.Property(x => x.EntityName)
            .HasMaxLength(100)
            .IsRequired();
        builder.Property(x => x.EntityId)
            .HasMaxLength(100)
            .IsRequired();
        builder.Property(x => x.Action)
            .HasMaxLength(20)
            .IsRequired();
        builder.Property(x => x.Details)
            .HasMaxLength(500);
        builder.Property(x => x.PerformedBy)
            .HasMaxLength(100)
            .IsRequired();
        builder.HasIndex(x => new { x.Module, x.EntityName, x.PerformedOn });
    }
}
