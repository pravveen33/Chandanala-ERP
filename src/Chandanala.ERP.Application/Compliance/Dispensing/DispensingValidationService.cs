using Chandanala.ERP.Domain.Compliance.Enums;
using Chandanala.ERP.Domain.Compliance.Security;
using Chandanala.ERP.Domain.Operations.Entities;

namespace Chandanala.ERP.Application.Compliance.Dispensing;

public sealed class DispensingValidationService : IDispensingValidationService
{
    public static class FailureCodes
    {
        public const string EmptyCart = "EMPTY_CART";
        public const string BatchExpired = "BATCH_EXPIRED";
        public const string BatchQuarantined = "BATCH_QUARANTINED";
        public const string BatchRecalled = "BATCH_RECALLED";
        public const string BatchBlocked = "BATCH_BLOCKED";
        public const string InsufficientStock = "INSUFFICIENT_STOCK";
        public const string ClassificationUnverified = "CLASSIFICATION_UNVERIFIED";
        public const string PrescriptionMissing = "PRESCRIPTION_MISSING";
        public const string PrescriptionNotVerified = "PRESCRIPTION_NOT_VERIFIED";
        public const string PrescriptionExpired = "PRESCRIPTION_EXPIRED";
        public const string PrescriberMissing = "PRESCRIBER_MISSING";
        public const string PatientMissing = "PATIENT_MISSING";
        public const string ScheduleXDuplicateRequired = "SCHEDULE_X_DUPLICATE_REQUIRED";
        public const string ExceedsPrescribedQuantity = "EXCEEDS_PRESCRIBED_QUANTITY";
        public const string LicenceInvalid = "LICENCE_INVALID";
        public const string PharmacistApprovalRequired = "PHARMACIST_APPROVAL_REQUIRED";
        public const string UnauthorizedOverrideBlocked = "UNAUTHORIZED_OVERRIDE_BLOCKED";
    }

    public DispensingValidationResult Validate(DispensingValidationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.CartLines);

        var codes = new List<string>();
        var reasons = new List<string>();

        if (request.CartLines.Count == 0)
        {
            codes.Add(FailureCodes.EmptyCart);
            reasons.Add("Cart contains no items to dispense.");
            return new DispensingValidationResult(false, false, false, codes, reasons);
        }

        var requiresPrescription = false;
        var requiresPharmacistApproval = false;
        var requiresStatutoryRegister = false;
        var requiresControlledLicence = false;
        var hasScheduleX = false;

        foreach (var line in request.CartLines)
        {
            if (line.BatchExpiryDate < line.AsOfDate)
            {
                AddFailure(codes, reasons, FailureCodes.BatchExpired,
                    $"Batch for '{line.MedicineName}' expired on {line.BatchExpiryDate:yyyy-MM-dd}.");
            }

            if (line.BatchStatus == BatchStatus.Quarantined)
            {
                AddFailure(codes, reasons, FailureCodes.BatchQuarantined,
                    $"Batch for '{line.MedicineName}' is quarantined and cannot be dispensed.");
            }
            else if (line.BatchStatus == BatchStatus.Recalled)
            {
                AddFailure(codes, reasons, FailureCodes.BatchRecalled,
                    $"Batch for '{line.MedicineName}' has been recalled and cannot be dispensed.");
            }
            else if (line.BatchStatus == BatchStatus.Blocked)
            {
                AddFailure(codes, reasons, FailureCodes.BatchBlocked,
                    $"Batch for '{line.MedicineName}' is blocked and cannot be dispensed.");
            }

            if (line.RequestedQuantity <= 0m || line.RequestedQuantity > line.BatchAvailableQuantity)
            {
                AddFailure(codes, reasons, FailureCodes.InsufficientStock,
                    $"Insufficient stock for '{line.MedicineName}' (requested {line.RequestedQuantity}, available {line.BatchAvailableQuantity}).");
            }

            var isRestricted = IsRestrictedMedicine(line);
            if (isRestricted && line.ClassificationVerificationStatus != RuleApprovalStatus.Verified)
            {
                AddFailure(codes, reasons, FailureCodes.ClassificationUnverified,
                    $"Regulatory classification for '{line.MedicineName}' is not Verified ({line.ClassificationVerificationStatus}).");
            }

            if (line.RequiresPrescription || isRestricted)
            {
                requiresPrescription = true;
            }

            if (line.PharmacistValidationRequired
                || line.ScheduleType is RegulatoryScheduleType.ScheduleH1 or RegulatoryScheduleType.ScheduleX
                || line.ControlledSubstanceType == ControlledSubstanceType.NdpsControlled)
            {
                requiresPharmacistApproval = true;
            }

            if (line.ScheduleType is RegulatoryScheduleType.ScheduleH1 or RegulatoryScheduleType.ScheduleX
                || line.ControlledSubstanceType == ControlledSubstanceType.NdpsControlled)
            {
                requiresStatutoryRegister = true;
            }

            if (line.ScheduleType == RegulatoryScheduleType.ScheduleX
                || line.ControlledSubstanceType == ControlledSubstanceType.NdpsControlled)
            {
                requiresControlledLicence = true;
            }

            if (line.ScheduleType == RegulatoryScheduleType.ScheduleX)
            {
                hasScheduleX = true;
            }
        }

        if (requiresControlledLicence && !request.HasActiveStoreLicence)
        {
            AddFailure(codes, reasons, FailureCodes.LicenceInvalid,
                "Active store licence is required for Schedule X or NDPS controlled dispensing.");
        }

        if (requiresPrescription)
        {
            ValidatePrescription(request, hasScheduleX, codes, reasons);
        }

        if (requiresPharmacistApproval)
        {
            var canApprove = PharmacyRoles
                .GetPermissionsForRole(request.ActorRole)
                .Contains(CompliancePermissions.DispensingApprove);

            if (request.HasPharmacistApproval && !canApprove)
            {
                AddFailure(codes, reasons, FailureCodes.UnauthorizedOverrideBlocked,
                    $"Role '{request.ActorRole}' is not authorized to approve restricted dispensing.");
            }
            else if (!request.HasPharmacistApproval)
            {
                AddFailure(codes, reasons, FailureCodes.PharmacistApprovalRequired,
                    "Explicit Registered Pharmacist approval is required before dispensing.");
            }
        }

        return new DispensingValidationResult(
            IsAllowed: codes.Count == 0,
            RequiresPharmacistApproval: requiresPharmacistApproval,
            RequiresStatutoryRegister: requiresStatutoryRegister,
            FailureCodes: codes,
            RejectionReasons: reasons);
    }

    private static void ValidatePrescription(
        DispensingValidationRequest request,
        bool hasScheduleX,
        List<string> codes,
        List<string> reasons)
    {
        var rx = request.Prescription;
        if (rx is null)
        {
            AddFailure(codes, reasons, FailureCodes.PrescriptionMissing,
                "A valid prescription is required for one or more restricted medicines.");
            return;
        }

        if (rx.Status is not (PrescriptionStatus.Verified or PrescriptionStatus.PartiallyDispensed))
        {
            AddFailure(codes, reasons, FailureCodes.PrescriptionNotVerified,
                $"Prescription must be Verified before dispensing (current status: {rx.Status}).");
        }

        var referenceDate = request.CartLines.Max(l => l.AsOfDate);
        if (rx.ValidUntil.HasValue && rx.ValidUntil.Value < referenceDate)
        {
            AddFailure(codes, reasons, FailureCodes.PrescriptionExpired,
                $"Prescription expired on {rx.ValidUntil.Value:yyyy-MM-dd}.");
        }

        if (string.IsNullOrWhiteSpace(rx.PrescriberName))
        {
            AddFailure(codes, reasons, FailureCodes.PrescriberMissing,
                "Prescriber name is required on the prescription.");
        }

        if (string.IsNullOrWhiteSpace(rx.PatientName))
        {
            AddFailure(codes, reasons, FailureCodes.PatientMissing,
                "Patient name is required on the prescription.");
        }

        if (hasScheduleX && !rx.IsDuplicateCopyRetained)
        {
            AddFailure(codes, reasons, FailureCodes.ScheduleXDuplicateRequired,
                "Schedule X dispensing requires retaining a duplicate copy of the prescription.");
        }

        var requestedByMedicine = request.CartLines
            .Where(l => l.RequiresPrescription || IsRestrictedMedicine(l))
            .GroupBy(l => l.MedicineId);

        foreach (var group in requestedByMedicine)
        {
            var totalRequested = group.Sum(l => l.RequestedQuantity);
            var medicineName = group.First().MedicineName;

            if (!rx.LineRemainingQuantities.TryGetValue(group.Key, out var remaining)
                || totalRequested > remaining)
            {
                AddFailure(codes, reasons, FailureCodes.ExceedsPrescribedQuantity,
                    $"Requested quantity ({totalRequested}) for '{medicineName}' exceeds remaining authorised prescription quantity ({remaining}).");
            }
        }
    }

    private static bool IsRestrictedMedicine(DispensingCartLine line) =>
        line.ScheduleType is RegulatoryScheduleType.ScheduleH
            or RegulatoryScheduleType.ScheduleH1
            or RegulatoryScheduleType.ScheduleX
        || line.ControlledSubstanceType == ControlledSubstanceType.NdpsControlled;

    private static void AddFailure(List<string> codes, List<string> reasons, string code, string reason)
    {
        if (!codes.Contains(code, StringComparer.Ordinal))
        {
            codes.Add(code);
        }

        reasons.Add(reason);
    }
}
