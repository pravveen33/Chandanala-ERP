using Chandanala.ERP.Application.Compliance;
using Chandanala.ERP.Domain.Compliance.Entities;
using Microsoft.EntityFrameworkCore;

namespace Chandanala.ERP.Infrastructure.Persistence;

public sealed class ComplianceDbContext : DbContext, IComplianceDbContext
{
    public ComplianceDbContext(DbContextOptions<ComplianceDbContext> options)
        : base(options)
    {
    }

    public DbSet<RegulatoryRuleMaster> RegulatoryRules => Set<RegulatoryRuleMaster>();

    public DbSet<Prescription> Prescriptions => Set<Prescription>();

    public DbSet<PrescriptionLine> PrescriptionLines => Set<PrescriptionLine>();

    public DbSet<ComplianceAuditEvent> ComplianceAuditEvents => Set<ComplianceAuditEvent>();

    public DbSet<ScheduleH1RegisterEntry> ScheduleH1RegisterEntries => Set<ScheduleH1RegisterEntry>();

    public DbSet<ScheduleXRecordEntry> ScheduleXRecordEntries => Set<ScheduleXRecordEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema("compliance");

        var complianceNamespace = typeof(RegulatoryRuleMaster).Namespace;
        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(ComplianceDbContext).Assembly,
            t => t.GetInterfaces().Any(i =>
                i.IsGenericType &&
                i.GetGenericTypeDefinition() == typeof(IEntityTypeConfiguration<>) &&
                i.GetGenericArguments()[0].Namespace == complianceNamespace));
    }
}
