using Chandanala.ERP.Domain.Common.Base;

namespace Chandanala.ERP.Domain.Compliance.Entities;

/// <summary>
/// Immutable append-only statutory record for Schedule X dispensing,
/// including duplicate prescription copy retention (default 2-year retention).
/// </summary>
public sealed class ScheduleXRecordEntry : BaseEntity
{
    private ScheduleXRecordEntry()
    {
    }

    public string EntryNumber { get; private set; } = string.Empty;

    public DateTimeOffset RecordedAtUtc { get; private set; }

    public Guid SaleId { get; private set; }

    public string InvoiceNumber { get; private set; } = string.Empty;

    public Guid PrescriptionId { get; private set; }

    public string PrescriptionNumber { get; private set; } = string.Empty;

    public string PatientName { get; private set; } = string.Empty;

    public string? PatientAddress { get; private set; }

    public string PrescriberName { get; private set; } = string.Empty;

    public string? PrescriberRegistrationNumber { get; private set; }

    public Guid MedicineId { get; private set; }

    public string MedicineNameSnapshot { get; private set; } = string.Empty;

    public Guid BatchId { get; private set; }

    public string BatchNumber { get; private set; } = string.Empty;

    public decimal QuantityDispensed { get; private set; }

    public string DuplicateCopyReference { get; private set; } = string.Empty;

    public string? DuplicateCopySha256 { get; private set; }

    public Guid DispensedByPharmacistId { get; private set; }

    public string DispensedByPharmacistName { get; private set; } = string.Empty;

    public DateOnly RetentionUntilDate { get; private set; }

    public static ScheduleXRecordEntry Create(
        string entryNumber,
        DateTimeOffset recordedAtUtc,
        Guid saleId,
        string invoiceNumber,
        Guid prescriptionId,
        string prescriptionNumber,
        string patientName,
        string prescriberName,
        Guid medicineId,
        string medicineNameSnapshot,
        Guid batchId,
        string batchNumber,
        decimal quantityDispensed,
        string duplicateCopyReference,
        Guid dispensedByPharmacistId,
        string dispensedByPharmacistName,
        string? patientAddress = null,
        string? prescriberRegistrationNumber = null,
        string? duplicateCopySha256 = null,
        DateOnly? retentionUntilDate = null)
    {
        if (string.IsNullOrWhiteSpace(entryNumber))
            throw new ArgumentException("EntryNumber is required.", nameof(entryNumber));

        if (saleId == Guid.Empty)
            throw new ArgumentException("SaleId is required.", nameof(saleId));

        if (string.IsNullOrWhiteSpace(invoiceNumber))
            throw new ArgumentException("InvoiceNumber is required.", nameof(invoiceNumber));

        if (prescriptionId == Guid.Empty)
            throw new ArgumentException("PrescriptionId is required.", nameof(prescriptionId));

        if (string.IsNullOrWhiteSpace(prescriptionNumber))
            throw new ArgumentException("PrescriptionNumber is required.", nameof(prescriptionNumber));

        if (string.IsNullOrWhiteSpace(patientName))
            throw new ArgumentException("PatientName is required.", nameof(patientName));

        if (string.IsNullOrWhiteSpace(prescriberName))
            throw new ArgumentException("PrescriberName is required.", nameof(prescriberName));

        if (medicineId == Guid.Empty)
            throw new ArgumentException("MedicineId is required.", nameof(medicineId));

        if (string.IsNullOrWhiteSpace(medicineNameSnapshot))
            throw new ArgumentException("MedicineNameSnapshot is required.", nameof(medicineNameSnapshot));

        if (batchId == Guid.Empty)
            throw new ArgumentException("BatchId is required.", nameof(batchId));

        if (string.IsNullOrWhiteSpace(batchNumber))
            throw new ArgumentException("BatchNumber is required.", nameof(batchNumber));

        if (quantityDispensed <= 0m)
            throw new ArgumentOutOfRangeException(nameof(quantityDispensed), "QuantityDispensed must be greater than zero.");

        if (string.IsNullOrWhiteSpace(duplicateCopyReference))
            throw new ArgumentException("DuplicateCopyReference is required for Schedule X dispensing.", nameof(duplicateCopyReference));

        if (dispensedByPharmacistId == Guid.Empty)
            throw new ArgumentException("DispensedByPharmacistId is required.", nameof(dispensedByPharmacistId));

        if (string.IsNullOrWhiteSpace(dispensedByPharmacistName))
            throw new ArgumentException("DispensedByPharmacistName is required.", nameof(dispensedByPharmacistName));

        var dispensingDate = DateOnly.FromDateTime(recordedAtUtc.UtcDateTime);

        return new ScheduleXRecordEntry
        {
            EntryNumber = entryNumber.Trim(),
            RecordedAtUtc = recordedAtUtc,
            SaleId = saleId,
            InvoiceNumber = invoiceNumber.Trim(),
            PrescriptionId = prescriptionId,
            PrescriptionNumber = prescriptionNumber.Trim(),
            PatientName = patientName.Trim(),
            PatientAddress = string.IsNullOrWhiteSpace(patientAddress) ? null : patientAddress.Trim(),
            PrescriberName = prescriberName.Trim(),
            PrescriberRegistrationNumber = string.IsNullOrWhiteSpace(prescriberRegistrationNumber)
                ? null
                : prescriberRegistrationNumber.Trim(),
            MedicineId = medicineId,
            MedicineNameSnapshot = medicineNameSnapshot.Trim(),
            BatchId = batchId,
            BatchNumber = batchNumber.Trim(),
            QuantityDispensed = quantityDispensed,
            DuplicateCopyReference = duplicateCopyReference.Trim(),
            DuplicateCopySha256 = string.IsNullOrWhiteSpace(duplicateCopySha256)
                ? null
                : duplicateCopySha256.Trim(),
            DispensedByPharmacistId = dispensedByPharmacistId,
            DispensedByPharmacistName = dispensedByPharmacistName.Trim(),
            RetentionUntilDate = retentionUntilDate ?? dispensingDate.AddYears(2)
        };
    }
}
