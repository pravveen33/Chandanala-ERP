using Chandanala.ERP.Domain.Compliance.Enums;

namespace Chandanala.ERP.Application.Compliance.Registers;

public sealed record RecordDispenseComplianceRequest(
    Guid SaleId,
    string InvoiceNumber,
    Guid PrescriptionId,
    string PrescriptionNumber,
    string PatientName,
    string? PatientAddress,
    string PrescriberName,
    string? PrescriberRegistrationNumber,
    Guid MedicineId,
    string MedicineNameSnapshot,
    Guid BatchId,
    string BatchNumber,
    decimal QuantityDispensed,
    RegulatoryScheduleType ScheduleType,
    ControlledSubstanceType ControlledSubstanceType,
    string? DuplicateCopyReference,
    string? DuplicateCopySha256,
    Guid DispensedByPharmacistId,
    string DispensedByPharmacistName,
    DateTimeOffset DispensedAtUtc);

public sealed record RecordDispenseComplianceResult(
    Guid? ScheduleH1EntryId,
    Guid? ScheduleXEntryId,
    Guid? AuditEventId,
    int RecordedCount);
