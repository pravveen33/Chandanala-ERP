using System.Security.Claims;
using Chandanala.ERP.Application.Compliance.Dispensing;
using Chandanala.ERP.Domain.Compliance.Enums;
using Chandanala.ERP.Domain.Compliance.Security;

namespace Chandanala.ERP.Application.Tests.Compliance;

public sealed class DispensingActorContextTests
{
    private static readonly DateOnly Today = new(2026, 12, 27);

    [Fact]
    public void FromPrincipal_UnauthenticatedOrNull_FailsClosed()
    {
        var nullResult = DispensingActorContext.FromPrincipal(null);
        Assert.False(nullResult.IsAuthenticated);
        Assert.False(nullResult.CanApproveDispensing);
        Assert.Null(nullResult.VerifiedByPharmacistId);

        var anon = new ClaimsPrincipal(new ClaimsIdentity());
        var anonResult = DispensingActorContext.FromPrincipal(anon);
        Assert.False(anonResult.IsAuthenticated);
        Assert.False(anonResult.CanApproveDispensing);
        Assert.Null(anonResult.VerifiedByPharmacistId);
    }

    [Fact]
    public void FromPrincipal_AuthorizedPharmacist_PopulatesRealUserId()
    {
        var userId = Guid.NewGuid();
        var principal = CreatePrincipal(userId, "pharm1", PharmacyRoles.RegisteredPharmacist);

        var actor = DispensingActorContext.FromPrincipal(principal);

        Assert.True(actor.IsAuthenticated);
        Assert.True(actor.CanApproveDispensing);
        Assert.Equal(PharmacyRoles.RegisteredPharmacist, actor.EffectiveRole);
        Assert.Equal(userId, actor.VerifiedByPharmacistId);
    }

    [Theory]
    [InlineData(RegulatoryScheduleType.ScheduleH1, ControlledSubstanceType.None)]
    [InlineData(RegulatoryScheduleType.ScheduleX, ControlledSubstanceType.None)]
    [InlineData(RegulatoryScheduleType.None, ControlledSubstanceType.NdpsControlled)]
    public void BillingOperatorClaim_IsRejectedForControlledDispensing(
        RegulatoryScheduleType scheduleType,
        ControlledSubstanceType controlledType)
    {
        var medicineId = Guid.NewGuid();
        var actor = DispensingActorContext.FromPrincipal(
            CreatePrincipal(Guid.NewGuid(), "cashier1", PharmacyRoles.BillingOperator));

        Assert.False(actor.CanApproveDispensing);
        Assert.Null(actor.VerifiedByPharmacistId);

        var validator = new DispensingValidationService();
        var result = validator.Validate(new DispensingValidationRequest(
            ActorRole: actor.EffectiveRole,
            HasActiveStoreLicence: true,
            CartLines:
            [
                new DispensingCartLine(
                    medicineId, "Controlled Med", scheduleType, controlledType,
                    RequiresPrescription: true,
                    PharmacistValidationRequired: true,
                    ClassificationVerificationStatus: RuleApprovalStatus.Verified,
                    RequestedQuantity: 5,
                    BatchAvailableQuantity: 20,
                    BatchExpiryDate: Today.AddMonths(6),
                    AsOfDate: Today)
            ],
            Prescription: new DispensingPrescriptionContext(
                Guid.NewGuid(), PrescriptionStatus.Verified, Today, Today.AddDays(7),
                "Dr. Rao", "TS-1234", "Patient A", IsDuplicateCopyRetained: true,
                VerifiedByPharmacistId: Guid.NewGuid(),
                LineRemainingQuantities: new Dictionary<Guid, decimal> { [medicineId] = 10 }),
            HasPharmacistApproval: actor.CanApproveDispensing));

        Assert.False(result.IsAllowed);
        Assert.Contains(DispensingValidationService.FailureCodes.PharmacistApprovalRequired, result.FailureCodes);
    }

    [Theory]
    [InlineData(RegulatoryScheduleType.ScheduleH1, ControlledSubstanceType.None)]
    [InlineData(RegulatoryScheduleType.ScheduleX, ControlledSubstanceType.None)]
    [InlineData(RegulatoryScheduleType.None, ControlledSubstanceType.NdpsControlled)]
    public void MissingPrescription_FailsClosedForControlledSchedules(
        RegulatoryScheduleType scheduleType,
        ControlledSubstanceType controlledType)
    {
        var pharmacistId = Guid.NewGuid();
        var actor = DispensingActorContext.FromPrincipal(
            CreatePrincipal(pharmacistId, "pharm1", PharmacyRoles.RegisteredPharmacist));

        var validator = new DispensingValidationService();
        var result = validator.Validate(new DispensingValidationRequest(
            ActorRole: actor.EffectiveRole,
            HasActiveStoreLicence: true,
            CartLines:
            [
                new DispensingCartLine(
                    Guid.NewGuid(), "Controlled Med", scheduleType, controlledType,
                    RequiresPrescription: true,
                    PharmacistValidationRequired: true,
                    ClassificationVerificationStatus: RuleApprovalStatus.Verified,
                    RequestedQuantity: 2,
                    BatchAvailableQuantity: 10,
                    BatchExpiryDate: Today.AddMonths(6),
                    AsOfDate: Today)
            ],
            Prescription: null,
            HasPharmacistApproval: actor.CanApproveDispensing));

        Assert.False(result.IsAllowed);
        Assert.Contains(DispensingValidationService.FailureCodes.PrescriptionMissing, result.FailureCodes);
    }

    private static ClaimsPrincipal CreatePrincipal(Guid userId, string username, params string[] roles)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, userId.ToString()),
            new(ClaimTypes.Name, username)
        };
        foreach (var role in roles)
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims, authenticationType: "TestCookie"));
    }
}
