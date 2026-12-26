namespace Chandanala.ERP.Application.Compliance.Registers;

public sealed record StatutoryRegisterFilter(
    DateOnly? FromDate = null,
    DateOnly? ToDate = null,
    string? SearchTerm = null);

public sealed record ScheduleH1RegisterRow(
    Guid Id,
    string EntryNumber,
    DateTimeOffset RecordedAtUtc,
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
    Guid DispensedByPharmacistId,
    string DispensedByPharmacistName,
    DateOnly RetentionUntilDate);

public sealed record ScheduleXRecordRow(
    Guid Id,
    string EntryNumber,
    DateTimeOffset RecordedAtUtc,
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
    string DuplicateCopyReference,
    string? DuplicateCopySha256,
    Guid DispensedByPharmacistId,
    string DispensedByPharmacistName,
    DateOnly RetentionUntilDate);
