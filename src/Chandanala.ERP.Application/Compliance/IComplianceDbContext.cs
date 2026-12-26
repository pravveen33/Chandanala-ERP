using Chandanala.ERP.Domain.Compliance.Entities;
using Microsoft.EntityFrameworkCore;

namespace Chandanala.ERP.Application.Compliance;

public interface IComplianceDbContext
{
    DbSet<RegulatoryRuleMaster> RegulatoryRules { get; }

    DbSet<Prescription> Prescriptions { get; }

    DbSet<PrescriptionLine> PrescriptionLines { get; }

    DbSet<ComplianceAuditEvent> ComplianceAuditEvents { get; }

    DbSet<ScheduleH1RegisterEntry> ScheduleH1RegisterEntries { get; }

    DbSet<ScheduleXRecordEntry> ScheduleXRecordEntries { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
