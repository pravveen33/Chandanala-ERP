using Chandanala.ERP.Domain.Common.Base;
using Chandanala.ERP.Domain.Compliance.Enums;

namespace Chandanala.ERP.Domain.Compliance.Entities;

public sealed class Prescription : AuditableEntity
{
    private readonly List<PrescriptionLine> _lines = new();

    private Prescription()
    {
    }

    public string PrescriptionNumber { get; private set; } = string.Empty;

    public DateOnly PrescriptionDate { get; private set; }

    public DateOnly? ValidUntil { get; private set; }

    public string PatientName { get; private set; } = string.Empty;

    public string? PatientPhone { get; private set; }

    public string? PatientIdentifier { get; private set; }

    public string PrescriberName { get; private set; } = string.Empty;

    public string? PrescriberRegistrationNumber { get; private set; }

    public string? PrescriberAddress { get; private set; }

    public string? DocumentReference { get; private set; }

    public string? DocumentSha256 { get; private set; }

    public bool IsDuplicateCopyRetained { get; private set; }

    public PrescriptionStatus Status { get; private set; } = PrescriptionStatus.Draft;

    public Guid? VerifiedByPharmacistId { get; private set; }

    public DateTimeOffset? VerifiedAtUtc { get; private set; }

    public string? RejectionReason { get; private set; }

    public ICollection<PrescriptionLine> Lines => _lines;

    public static Prescription Create(
        string prescriptionNumber,
        DateOnly prescriptionDate,
        string patientName,
        string prescriberName,
        DateOnly? validUntil = null,
        string? patientPhone = null,
        string? patientIdentifier = null,
        string? prescriberRegistrationNumber = null,
        string? prescriberAddress = null,
        string? documentReference = null,
        string? documentSha256 = null,
        bool isDuplicateCopyRetained = false)
    {
        if (string.IsNullOrWhiteSpace(prescriptionNumber))
            throw new ArgumentException("PrescriptionNumber is required.", nameof(prescriptionNumber));

        if (string.IsNullOrWhiteSpace(patientName))
            throw new ArgumentException("PatientName is required.", nameof(patientName));

        if (string.IsNullOrWhiteSpace(prescriberName))
            throw new ArgumentException("PrescriberName is required.", nameof(prescriberName));

        if (validUntil.HasValue && validUntil.Value < prescriptionDate)
            throw new ArgumentException("ValidUntil cannot be earlier than PrescriptionDate.", nameof(validUntil));

        return new Prescription
        {
            PrescriptionNumber = prescriptionNumber.Trim(),
            PrescriptionDate = prescriptionDate,
            ValidUntil = validUntil,
            PatientName = patientName.Trim(),
            PatientPhone = string.IsNullOrWhiteSpace(patientPhone) ? null : patientPhone.Trim(),
            PatientIdentifier = string.IsNullOrWhiteSpace(patientIdentifier) ? null : patientIdentifier.Trim(),
            PrescriberName = prescriberName.Trim(),
            PrescriberRegistrationNumber = string.IsNullOrWhiteSpace(prescriberRegistrationNumber)
                ? null
                : prescriberRegistrationNumber.Trim(),
            PrescriberAddress = string.IsNullOrWhiteSpace(prescriberAddress) ? null : prescriberAddress.Trim(),
            DocumentReference = string.IsNullOrWhiteSpace(documentReference) ? null : documentReference.Trim(),
            DocumentSha256 = string.IsNullOrWhiteSpace(documentSha256) ? null : documentSha256.Trim().ToLowerInvariant(),
            IsDuplicateCopyRetained = isDuplicateCopyRetained,
            Status = PrescriptionStatus.Draft
        };
    }

    public PrescriptionLine AddLine(
        Guid medicineId,
        string medicineNameSnapshot,
        decimal quantityPrescribed,
        string? strengthSnapshot = null,
        string? dosageInstructions = null)
    {
        if (Status is not (PrescriptionStatus.Draft or PrescriptionStatus.PendingPharmacistReview))
            throw new InvalidOperationException($"Cannot add lines to a prescription in {Status} status.");

        var line = PrescriptionLine.Create(
            Id,
            medicineId,
            medicineNameSnapshot,
            quantityPrescribed,
            strengthSnapshot,
            dosageInstructions);

        _lines.Add(line);
        return line;
    }

    public void SubmitForPharmacistReview()
    {
        if (Status != PrescriptionStatus.Draft)
            throw new InvalidOperationException($"Only Draft prescriptions can be submitted for review (current: {Status}).");

        Status = PrescriptionStatus.PendingPharmacistReview;
    }

    public void Verify(Guid pharmacistId, DateTimeOffset verifiedAtUtc)
    {
        if (pharmacistId == Guid.Empty)
            throw new ArgumentException("PharmacistId is required.", nameof(pharmacistId));

        if (Status is not (PrescriptionStatus.Draft or PrescriptionStatus.PendingPharmacistReview))
            throw new InvalidOperationException($"Cannot verify prescription in {Status} status.");

        Status = PrescriptionStatus.Verified;
        VerifiedByPharmacistId = pharmacistId;
        VerifiedAtUtc = verifiedAtUtc;
        RejectionReason = null;
    }

    public void Reject(Guid pharmacistId, string reason, DateTimeOffset rejectedAtUtc)
    {
        if (pharmacistId == Guid.Empty)
            throw new ArgumentException("PharmacistId is required.", nameof(pharmacistId));

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Rejection reason is required.", nameof(reason));

        if (Status is not (PrescriptionStatus.Draft or PrescriptionStatus.PendingPharmacistReview))
            throw new InvalidOperationException($"Cannot reject prescription in {Status} status.");

        Status = PrescriptionStatus.Rejected;
        VerifiedByPharmacistId = pharmacistId;
        VerifiedAtUtc = rejectedAtUtc;
        RejectionReason = reason.Trim();
    }

    public void MarkDuplicateCopyRetained(bool retained = true) => IsDuplicateCopyRetained = retained;
}
