using Chandanala.ERP.Domain.Common.Base;
using Chandanala.ERP.Domain.Compliance.Enums;

namespace Chandanala.ERP.Domain.Compliance.Entities;

public sealed class RegulatoryRuleMaster : AuditableEntity
{
    private RegulatoryRuleMaster()
    {
    }

    public string RuleCode { get; private set; } = string.Empty;

    public string LegalReference { get; private set; } = string.Empty;

    public string SourceDocument { get; private set; } = string.Empty;

    public RegulatoryScheduleType ScheduleType { get; private set; }

    public ControlledSubstanceType ControlledSubstanceType { get; private set; }

    public DateOnly EffectiveFrom { get; private set; }

    public DateOnly? EffectiveTo { get; private set; }

    public string? AmendmentHistory { get; private set; }

    public DateOnly? VerifiedDate { get; private set; }

    public RuleApprovalStatus ApprovalStatus { get; private set; } = RuleApprovalStatus.Draft;

    public bool IsActive { get; private set; }

    public static RegulatoryRuleMaster Create(
        string ruleCode,
        string legalReference,
        string sourceDocument,
        RegulatoryScheduleType scheduleType,
        ControlledSubstanceType controlledSubstanceType,
        DateOnly effectiveFrom,
        DateOnly? effectiveTo = null,
        string? amendmentHistory = null)
    {
        if (string.IsNullOrWhiteSpace(ruleCode))
            throw new ArgumentException("RuleCode is required.", nameof(ruleCode));

        if (string.IsNullOrWhiteSpace(legalReference))
            throw new ArgumentException("LegalReference is required.", nameof(legalReference));

        if (string.IsNullOrWhiteSpace(sourceDocument))
            throw new ArgumentException("SourceDocument is required.", nameof(sourceDocument));

        if (effectiveTo.HasValue && effectiveTo.Value < effectiveFrom)
            throw new ArgumentException("EffectiveTo cannot be earlier than EffectiveFrom.", nameof(effectiveTo));

        return new RegulatoryRuleMaster
        {
            RuleCode = ruleCode.Trim(),
            LegalReference = legalReference.Trim(),
            SourceDocument = sourceDocument.Trim(),
            ScheduleType = scheduleType,
            ControlledSubstanceType = controlledSubstanceType,
            EffectiveFrom = effectiveFrom,
            EffectiveTo = effectiveTo,
            AmendmentHistory = string.IsNullOrWhiteSpace(amendmentHistory) ? null : amendmentHistory.Trim(),
            ApprovalStatus = RuleApprovalStatus.Draft,
            IsActive = false
        };
    }

    public void SubmitForVerification()
    {
        if (ApprovalStatus != RuleApprovalStatus.Draft)
            throw new InvalidOperationException($"Only Draft rules can be submitted for verification (current: {ApprovalStatus}).");

        ApprovalStatus = RuleApprovalStatus.PendingVerification;
    }

    public void Verify(DateOnly verifiedDate)
    {
        if (ApprovalStatus is not (RuleApprovalStatus.Draft or RuleApprovalStatus.PendingVerification))
            throw new InvalidOperationException($"Cannot verify rule in {ApprovalStatus} status.");

        ApprovalStatus = RuleApprovalStatus.Verified;
        VerifiedDate = verifiedDate;
        IsActive = true;
    }

    public void Supersede(DateOnly effectiveTo)
    {
        if (effectiveTo < EffectiveFrom)
            throw new ArgumentException("EffectiveTo cannot be earlier than EffectiveFrom.", nameof(effectiveTo));

        ApprovalStatus = RuleApprovalStatus.Superseded;
        EffectiveTo = effectiveTo;
        IsActive = false;
    }
}
