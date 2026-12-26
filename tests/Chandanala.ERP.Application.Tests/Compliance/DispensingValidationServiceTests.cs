using Chandanala.ERP.Application.Compliance.Dispensing;
using Chandanala.ERP.Domain.Compliance.Enums;
using Chandanala.ERP.Domain.Compliance.Security;

namespace Chandanala.ERP.Application.Tests.Compliance;

public sealed class DispensingValidationServiceTests
{
    private static readonly DateOnly Today = new(2026, 12, 26);
    private readonly DispensingValidationService _sut = new();

    [Fact]
    public void Validate_OtcNonRestrictedMedicine_PassesWithoutPrescription()
    {
        var medId = Guid.NewGuid();
        var request = new DispensingValidationRequest(
            ActorRole: PharmacyRoles.BillingOperator,
            HasActiveStoreLicence: true,
            CartLines:
            [
                CreateLine(medId, "Dolo 650", RegulatoryScheduleType.None, ControlledSubstanceType.None,
                    requiresPrescription: false, pharmacistValidationRequired: false,
                    RuleApprovalStatus.Draft, requestedQty: 2m, availableQty: 10m, expiryDate: Today.AddMonths(6))
            ],
            Prescription: null,
            HasPharmacistApproval: false);

        var result = _sut.Validate(request);

        Assert.True(result.IsAllowed);
        Assert.False(result.RequiresPharmacistApproval);
        Assert.False(result.RequiresStatutoryRegister);
        Assert.Empty(result.FailureCodes);
    }

    [Fact]
    public void Validate_ScheduleH_BlockedWithoutPrescription_PassesWithVerifiedPrescription()
    {
        var medId = Guid.NewGuid();
        var line = CreateLine(medId, "Amoxicillin 500", RegulatoryScheduleType.ScheduleH, ControlledSubstanceType.None,
            requiresPrescription: true, pharmacistValidationRequired: false,
            RuleApprovalStatus.Verified, requestedQty: 10m, availableQty: 50m, expiryDate: Today.AddMonths(6));

        var blocked = _sut.Validate(new DispensingValidationRequest(
            PharmacyRoles.BillingOperator, true, [line], Prescription: null, HasPharmacistApproval: false));

        Assert.False(blocked.IsAllowed);
        Assert.Contains(DispensingValidationService.FailureCodes.PrescriptionMissing, blocked.FailureCodes);

        var rx = CreateValidPrescription(medId, remainingQty: 10m, isDuplicateCopyRetained: false);
        var allowed = _sut.Validate(new DispensingValidationRequest(
            PharmacyRoles.BillingOperator, true, [line], rx, HasPharmacistApproval: false));

        Assert.True(allowed.IsAllowed);
        Assert.False(allowed.RequiresStatutoryRegister);
    }

    [Fact]
    public void Validate_ScheduleH1_BlockedWithoutPharmacistApproval_AndRequiresStatutoryRegister()
    {
        var medId = Guid.NewGuid();
        var line = CreateLine(medId, "Cefixime 200", RegulatoryScheduleType.ScheduleH1, ControlledSubstanceType.None,
            requiresPrescription: true, pharmacistValidationRequired: false,
            RuleApprovalStatus.Verified, requestedQty: 6m, availableQty: 20m, expiryDate: Today.AddMonths(6));
        var rx = CreateValidPrescription(medId, remainingQty: 6m, isDuplicateCopyRetained: false);

        var blocked = _sut.Validate(new DispensingValidationRequest(
            PharmacyRoles.RegisteredPharmacist, true, [line], rx, HasPharmacistApproval: false));

        Assert.False(blocked.IsAllowed);
        Assert.True(blocked.RequiresPharmacistApproval);
        Assert.True(blocked.RequiresStatutoryRegister);
        Assert.Contains(DispensingValidationService.FailureCodes.PharmacistApprovalRequired, blocked.FailureCodes);

        var allowed = _sut.Validate(new DispensingValidationRequest(
            PharmacyRoles.RegisteredPharmacist, true, [line], rx, HasPharmacistApproval: true));

        Assert.True(allowed.IsAllowed);
        Assert.True(allowed.RequiresStatutoryRegister);
    }

    [Fact]
    public void Validate_ScheduleX_BlockedWhenDuplicateCopyNotRetained_OrLicenceInvalid()
    {
        var medId = Guid.NewGuid();
        var line = CreateLine(medId, "Alprazolam 0.5", RegulatoryScheduleType.ScheduleX, ControlledSubstanceType.None,
            requiresPrescription: true, pharmacistValidationRequired: true,
            RuleApprovalStatus.Verified, requestedQty: 5m, availableQty: 20m, expiryDate: Today.AddMonths(6));
        var rxNoDup = CreateValidPrescription(medId, remainingQty: 5m, isDuplicateCopyRetained: false);

        var blocked = _sut.Validate(new DispensingValidationRequest(
            PharmacyRoles.RegisteredPharmacist, HasActiveStoreLicence: false, [line], rxNoDup, HasPharmacistApproval: true));

        Assert.False(blocked.IsAllowed);
        Assert.True(blocked.RequiresStatutoryRegister);
        Assert.Contains(DispensingValidationService.FailureCodes.ScheduleXDuplicateRequired, blocked.FailureCodes);
        Assert.Contains(DispensingValidationService.FailureCodes.LicenceInvalid, blocked.FailureCodes);
    }

    [Fact]
    public void Validate_NdpsControlled_BlockedWhenClassificationUnverified_OrLicenceInvalid()
    {
        var medId = Guid.NewGuid();
        var line = CreateLine(medId, "Morphine Sulfate", RegulatoryScheduleType.ScheduleX, ControlledSubstanceType.NdpsControlled,
            requiresPrescription: true, pharmacistValidationRequired: true,
            RuleApprovalStatus.Draft, requestedQty: 2m, availableQty: 10m, expiryDate: Today.AddMonths(6));
        var rx = CreateValidPrescription(medId, remainingQty: 2m, isDuplicateCopyRetained: true);

        var result = _sut.Validate(new DispensingValidationRequest(
            PharmacyRoles.RegisteredPharmacist, HasActiveStoreLicence: false, [line], rx, HasPharmacistApproval: true));

        Assert.False(result.IsAllowed);
        Assert.Contains(DispensingValidationService.FailureCodes.ClassificationUnverified, result.FailureCodes);
        Assert.Contains(DispensingValidationService.FailureCodes.LicenceInvalid, result.FailureCodes);
    }

    [Fact]
    public void Validate_RepeatDispense_BlockedWhenExceedingRemainingAuthorisedQuantity()
    {
        var medId = Guid.NewGuid();
        var line = CreateLine(medId, "Amoxicillin 500", RegulatoryScheduleType.ScheduleH, ControlledSubstanceType.None,
            requiresPrescription: true, pharmacistValidationRequired: false,
            RuleApprovalStatus.Verified, requestedQty: 6m, availableQty: 20m, expiryDate: Today.AddMonths(6));
        var rx = CreateValidPrescription(medId, remainingQty: 4m, isDuplicateCopyRetained: false) with
        {
            Status = PrescriptionStatus.PartiallyDispensed
        };

        var result = _sut.Validate(new DispensingValidationRequest(
            PharmacyRoles.BillingOperator, true, [line], rx, HasPharmacistApproval: false));

        Assert.False(result.IsAllowed);
        Assert.Contains(DispensingValidationService.FailureCodes.ExceedsPrescribedQuantity, result.FailureCodes);
    }

    [Fact]
    public void Validate_BillingOperator_BlockedFromSelfApprovingRestrictedDispensing()
    {
        var medId = Guid.NewGuid();
        var line = CreateLine(medId, "Cefixime 200", RegulatoryScheduleType.ScheduleH1, ControlledSubstanceType.None,
            requiresPrescription: true, pharmacistValidationRequired: true,
            RuleApprovalStatus.Verified, requestedQty: 5m, availableQty: 20m, expiryDate: Today.AddMonths(6));
        var rx = CreateValidPrescription(medId, remainingQty: 5m, isDuplicateCopyRetained: false);

        var result = _sut.Validate(new DispensingValidationRequest(
            PharmacyRoles.BillingOperator, true, [line], rx, HasPharmacistApproval: true));

        Assert.False(result.IsAllowed);
        Assert.Contains(DispensingValidationService.FailureCodes.UnauthorizedOverrideBlocked, result.FailureCodes);
    }

    [Fact]
    public void Validate_ExpiredBatch_IsBlocked()
    {
        var medId = Guid.NewGuid();
        var line = CreateLine(medId, "Dolo 650", RegulatoryScheduleType.None, ControlledSubstanceType.None,
            requiresPrescription: false, pharmacistValidationRequired: false,
            RuleApprovalStatus.Draft, requestedQty: 1m, availableQty: 10m, expiryDate: Today.AddDays(-1));

        var result = _sut.Validate(new DispensingValidationRequest(
            PharmacyRoles.BillingOperator, true, [line], Prescription: null, HasPharmacistApproval: false));

        Assert.False(result.IsAllowed);
        Assert.Contains(DispensingValidationService.FailureCodes.BatchExpired, result.FailureCodes);
    }

    private static DispensingCartLine CreateLine(
        Guid medicineId,
        string name,
        RegulatoryScheduleType scheduleType,
        ControlledSubstanceType controlledType,
        bool requiresPrescription,
        bool pharmacistValidationRequired,
        RuleApprovalStatus verificationStatus,
        decimal requestedQty,
        decimal availableQty,
        DateOnly expiryDate) =>
        new(
            MedicineId: medicineId,
            MedicineName: name,
            ScheduleType: scheduleType,
            ControlledSubstanceType: controlledType,
            RequiresPrescription: requiresPrescription,
            PharmacistValidationRequired: pharmacistValidationRequired,
            ClassificationVerificationStatus: verificationStatus,
            RequestedQuantity: requestedQty,
            BatchAvailableQuantity: availableQty,
            BatchExpiryDate: expiryDate,
            AsOfDate: Today);

    private static DispensingPrescriptionContext CreateValidPrescription(
        Guid medicineId,
        decimal remainingQty,
        bool isDuplicateCopyRetained) =>
        new(
            PrescriptionId: Guid.NewGuid(),
            Status: PrescriptionStatus.Verified,
            PrescriptionDate: Today,
            ValidUntil: Today.AddDays(7),
            PrescriberName: "Dr. K. Sharma",
            PrescriberRegistrationNumber: "TSMC-12345",
            PatientName: "Sita Devi",
            IsDuplicateCopyRetained: isDuplicateCopyRetained,
            VerifiedByPharmacistId: Guid.NewGuid(),
            LineRemainingQuantities: new Dictionary<Guid, decimal> { [medicineId] = remainingQty });
}
