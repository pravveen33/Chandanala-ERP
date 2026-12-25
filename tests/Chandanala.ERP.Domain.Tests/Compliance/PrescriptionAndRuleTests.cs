using Chandanala.ERP.Domain.Compliance.Entities;
using Chandanala.ERP.Domain.Compliance.Enums;

namespace Chandanala.ERP.Domain.Tests.Compliance;

public sealed class PrescriptionAndRuleTests
{
    [Fact]
    public void Prescription_Create_DefaultsToDraftAndTracksDuplicateCopyRetention()
    {
        var rx = Prescription.Create(
            prescriptionNumber: "RX-2026-0001",
            prescriptionDate: new DateOnly(2026, 12, 25),
            patientName: "Sita Devi",
            prescriberName: "Dr. K. Sharma",
            prescriberRegistrationNumber: "TSMC-12345",
            isDuplicateCopyRetained: false);

        Assert.Equal(PrescriptionStatus.Draft, rx.Status);
        Assert.False(rx.IsDuplicateCopyRetained);

        rx.MarkDuplicateCopyRetained(true);
        Assert.True(rx.IsDuplicateCopyRetained);

        var pharmacistId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        rx.SubmitForPharmacistReview();
        Assert.Equal(PrescriptionStatus.PendingPharmacistReview, rx.Status);

        rx.Verify(pharmacistId, now);
        Assert.Equal(PrescriptionStatus.Verified, rx.Status);
        Assert.Equal(pharmacistId, rx.VerifiedByPharmacistId);
        Assert.Equal(now, rx.VerifiedAtUtc);
    }

    [Fact]
    public void RegulatoryRuleMaster_Create_DefaultsToDraftInactive_AndSeparatesScheduleFromControlledSubstance()
    {
        var rule = RegulatoryRuleMaster.Create(
            ruleCode: "RULE-SCH-H1-001",
            legalReference: "Drugs and Cosmetics Rules, Schedule H1",
            sourceDocument: "CDSCO Gazette G.S.R. 588(E)",
            scheduleType: RegulatoryScheduleType.ScheduleH1,
            controlledSubstanceType: ControlledSubstanceType.None,
            effectiveFrom: new DateOnly(2026, 1, 1));

        Assert.Equal(RuleApprovalStatus.Draft, rule.ApprovalStatus);
        Assert.False(rule.IsActive);
        Assert.Equal(RegulatoryScheduleType.ScheduleH1, rule.ScheduleType);
        Assert.Equal(ControlledSubstanceType.None, rule.ControlledSubstanceType);

        var ndpsRule = RegulatoryRuleMaster.Create(
            ruleCode: "RULE-NDPS-001",
            legalReference: "NDPS Act 1985 / Schedule X",
            sourceDocument: "Narcotics Control Notification",
            scheduleType: RegulatoryScheduleType.ScheduleX,
            controlledSubstanceType: ControlledSubstanceType.NdpsControlled,
            effectiveFrom: new DateOnly(2026, 1, 1));

        Assert.Equal(RegulatoryScheduleType.ScheduleX, ndpsRule.ScheduleType);
        Assert.Equal(ControlledSubstanceType.NdpsControlled, ndpsRule.ControlledSubstanceType);

        ndpsRule.Verify(new DateOnly(2026, 12, 25));
        Assert.Equal(RuleApprovalStatus.Verified, ndpsRule.ApprovalStatus);
        Assert.True(ndpsRule.IsActive);
    }
}
