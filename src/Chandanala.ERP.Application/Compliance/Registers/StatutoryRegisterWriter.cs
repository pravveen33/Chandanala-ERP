using Chandanala.ERP.Domain.Compliance.Entities;
using Chandanala.ERP.Domain.Compliance.Enums;
using Chandanala.ERP.Domain.Compliance.Security;

namespace Chandanala.ERP.Application.Compliance.Registers;

public sealed class StatutoryRegisterWriter : IStatutoryRegisterWriter
{
    private readonly IComplianceDbContext _complianceDb;

    public StatutoryRegisterWriter(IComplianceDbContext complianceDb)
    {
        _complianceDb = complianceDb ?? throw new ArgumentNullException(nameof(complianceDb));
    }

    public async Task<RecordDispenseComplianceResult> RecordDispenseAsync(
        RecordDispenseComplianceRequest request,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.ScheduleType == RegulatoryScheduleType.ScheduleH1)
        {
            var entryNumber = BuildEntryNumber("H1", request.DispensedAtUtc);
            var entry = ScheduleH1RegisterEntry.Create(
                entryNumber: entryNumber,
                recordedAtUtc: request.DispensedAtUtc,
                saleId: request.SaleId,
                invoiceNumber: request.InvoiceNumber,
                prescriptionId: request.PrescriptionId,
                prescriptionNumber: request.PrescriptionNumber,
                patientName: request.PatientName,
                prescriberName: request.PrescriberName,
                medicineId: request.MedicineId,
                medicineNameSnapshot: request.MedicineNameSnapshot,
                batchId: request.BatchId,
                batchNumber: request.BatchNumber,
                quantityDispensed: request.QuantityDispensed,
                dispensedByPharmacistId: request.DispensedByPharmacistId,
                dispensedByPharmacistName: request.DispensedByPharmacistName,
                patientAddress: request.PatientAddress,
                prescriberRegistrationNumber: request.PrescriberRegistrationNumber);

            var auditEvent = ComplianceAuditEvent.Create(
                occurredAtUtc: request.DispensedAtUtc,
                actorUserId: request.DispensedByPharmacistId,
                actorRole: PharmacyRoles.RegisteredPharmacist,
                plane: "Compliance",
                entityType: nameof(ScheduleH1RegisterEntry),
                entityId: entry.Id.ToString(),
                action: "ScheduleH1DispenseRecorded",
                reason: $"Invoice {request.InvoiceNumber}",
                approvedByUserId: request.DispensedByPharmacistId,
                evidenceReference: entry.EntryNumber);

            _complianceDb.ScheduleH1RegisterEntries.Add(entry);
            _complianceDb.ComplianceAuditEvents.Add(auditEvent);
            await _complianceDb.SaveChangesAsync(ct);

            return new RecordDispenseComplianceResult(
                ScheduleH1EntryId: entry.Id,
                ScheduleXEntryId: null,
                AuditEventId: auditEvent.Id,
                RecordedCount: 1);
        }

        if (request.ScheduleType == RegulatoryScheduleType.ScheduleX)
        {
            var entryNumber = BuildEntryNumber("X", request.DispensedAtUtc);
            var entry = ScheduleXRecordEntry.Create(
                entryNumber: entryNumber,
                recordedAtUtc: request.DispensedAtUtc,
                saleId: request.SaleId,
                invoiceNumber: request.InvoiceNumber,
                prescriptionId: request.PrescriptionId,
                prescriptionNumber: request.PrescriptionNumber,
                patientName: request.PatientName,
                prescriberName: request.PrescriberName,
                medicineId: request.MedicineId,
                medicineNameSnapshot: request.MedicineNameSnapshot,
                batchId: request.BatchId,
                batchNumber: request.BatchNumber,
                quantityDispensed: request.QuantityDispensed,
                duplicateCopyReference: request.DuplicateCopyReference!,
                dispensedByPharmacistId: request.DispensedByPharmacistId,
                dispensedByPharmacistName: request.DispensedByPharmacistName,
                patientAddress: request.PatientAddress,
                prescriberRegistrationNumber: request.PrescriberRegistrationNumber,
                duplicateCopySha256: request.DuplicateCopySha256);

            var auditEvent = ComplianceAuditEvent.Create(
                occurredAtUtc: request.DispensedAtUtc,
                actorUserId: request.DispensedByPharmacistId,
                actorRole: PharmacyRoles.RegisteredPharmacist,
                plane: "Compliance",
                entityType: nameof(ScheduleXRecordEntry),
                entityId: entry.Id.ToString(),
                action: "ScheduleXDispenseRecorded",
                reason: $"Invoice {request.InvoiceNumber}",
                approvedByUserId: request.DispensedByPharmacistId,
                evidenceReference: entry.EntryNumber);

            _complianceDb.ScheduleXRecordEntries.Add(entry);
            _complianceDb.ComplianceAuditEvents.Add(auditEvent);
            await _complianceDb.SaveChangesAsync(ct);

            return new RecordDispenseComplianceResult(
                ScheduleH1EntryId: null,
                ScheduleXEntryId: entry.Id,
                AuditEventId: auditEvent.Id,
                RecordedCount: 1);
        }

        if (request.ControlledSubstanceType == ControlledSubstanceType.NdpsControlled)
        {
            var auditEvent = ComplianceAuditEvent.Create(
                occurredAtUtc: request.DispensedAtUtc,
                actorUserId: request.DispensedByPharmacistId,
                actorRole: PharmacyRoles.RegisteredPharmacist,
                plane: "Compliance",
                entityType: "NdpsDispense",
                entityId: request.SaleId.ToString(),
                action: "NdpsDispenseRecorded",
                reason: $"Invoice {request.InvoiceNumber} ({request.MedicineNameSnapshot}, Qty {request.QuantityDispensed})",
                approvedByUserId: request.DispensedByPharmacistId,
                evidenceReference: request.PrescriptionNumber);

            _complianceDb.ComplianceAuditEvents.Add(auditEvent);
            await _complianceDb.SaveChangesAsync(ct);

            return new RecordDispenseComplianceResult(
                ScheduleH1EntryId: null,
                ScheduleXEntryId: null,
                AuditEventId: auditEvent.Id,
                RecordedCount: 1);
        }

        return new RecordDispenseComplianceResult(
            ScheduleH1EntryId: null,
            ScheduleXEntryId: null,
            AuditEventId: null,
            RecordedCount: 0);
    }

    private static string BuildEntryNumber(string prefix, DateTimeOffset dispensedAtUtc)
        => $"{prefix}-{dispensedAtUtc:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";
}
