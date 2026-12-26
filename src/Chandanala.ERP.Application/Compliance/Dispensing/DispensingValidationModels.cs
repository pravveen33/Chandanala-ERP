using Chandanala.ERP.Domain.Compliance.Enums;

namespace Chandanala.ERP.Application.Compliance.Dispensing;

public sealed record DispensingCartLine(
    Guid MedicineId,
    string MedicineName,
    RegulatoryScheduleType ScheduleType,
    ControlledSubstanceType ControlledSubstanceType,
    bool RequiresPrescription,
    bool PharmacistValidationRequired,
    RuleApprovalStatus ClassificationVerificationStatus,
    decimal RequestedQuantity,
    decimal BatchAvailableQuantity,
    DateOnly BatchExpiryDate,
    DateOnly AsOfDate);

public sealed record DispensingPrescriptionContext(
    Guid PrescriptionId,
    PrescriptionStatus Status,
    DateOnly PrescriptionDate,
    DateOnly? ValidUntil,
    string? PrescriberName,
    string? PrescriberRegistrationNumber,
    string? PatientName,
    bool IsDuplicateCopyRetained,
    Guid? VerifiedByPharmacistId,
    IReadOnlyDictionary<Guid, decimal> LineRemainingQuantities);

public sealed record DispensingValidationRequest(
    string ActorRole,
    bool HasActiveStoreLicence,
    IReadOnlyList<DispensingCartLine> CartLines,
    DispensingPrescriptionContext? Prescription,
    bool HasPharmacistApproval);

public sealed record DispensingValidationResult(
    bool IsAllowed,
    bool RequiresPharmacistApproval,
    bool RequiresStatutoryRegister,
    IReadOnlyList<string> FailureCodes,
    IReadOnlyList<string> RejectionReasons);
