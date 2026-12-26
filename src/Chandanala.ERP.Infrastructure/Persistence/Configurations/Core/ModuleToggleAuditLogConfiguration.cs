using Chandanala.ERP.Domain.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chandanala.ERP.Infrastructure.Persistence.Configurations.Core;

public sealed class ModuleToggleAuditLogConfiguration : IEntityTypeConfiguration<ModuleToggleAuditLog>
{
    public void Configure(EntityTypeBuilder<ModuleToggleAuditLog> builder)
    {
        builder.ToTable("module_toggle_audit_logs", "core");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.ModuleKey).HasMaxLength(100).IsRequired();
        builder.Property(x => x.OldIsEnabled).IsRequired();
        builder.Property(x => x.NewIsEnabled).IsRequired();
        builder.Property(x => x.Reason).HasMaxLength(500).IsRequired();
        builder.Property(x => x.ChangedBy).HasMaxLength(120).IsRequired();
        builder.Property(x => x.ApprovedBy).HasMaxLength(120).IsRequired();
        builder.Property(x => x.ChangedAtUtc).IsRequired();

        builder.HasIndex(x => x.ModuleKey);
        builder.HasIndex(x => x.ChangedAtUtc);
    }
}
