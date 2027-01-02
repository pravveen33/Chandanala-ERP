namespace Chandanala.ERP.Application.Compliance.Registers;

public enum ScheduleRegisterExportFormat
{
    Csv = 1,
    Json = 2
}

public sealed record ScheduleRegisterFilterRequest(
    DateOnly FromDate,
    DateOnly ToDate,
    string? ScheduleClass = null,
    string? InvoiceNumber = null,
    string? BatchNumber = null,
    string? SearchTerm = null);

public sealed record ScheduleRegisterEntryRow(
    Guid TenantId,
    string ScheduleClass,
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
    DateOnly? ExpiryDate,
    decimal QuantityDispensed,
    Guid DispensedByPharmacistId,
    string DispensedByPharmacistName,
    DateOnly RetentionUntilDate,
    string? DuplicateCopyReference = null,
    string? DuplicateCopySha256 = null);

public sealed record ScheduleRegisterExportArtifact(
    string FileName,
    string ContentType,
    byte[] Content);

/// <summary>
/// Strictly read-only, deterministic, BOM-free UTF-8 filter and exporter for Schedule H1 / Schedule X registers.
/// </summary>
public interface IScheduleRegisterExporter
{
    IReadOnlyList<ScheduleRegisterEntryRow> FilterAndSort(
        IReadOnlyList<ScheduleRegisterEntryRow> rows,
        ScheduleRegisterFilterRequest filter);

    ScheduleRegisterExportArtifact Export(
        IReadOnlyList<ScheduleRegisterEntryRow> rows,
        ScheduleRegisterFilterRequest filter,
        ScheduleRegisterExportFormat format);
}
