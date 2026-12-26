using Chandanala.ERP.Domain.Common.Base;

namespace Chandanala.ERP.Domain.Core;

public sealed class ModuleToggleAuditLog : BaseEntity
{
    private ModuleToggleAuditLog()
    {
    }

    public string ModuleKey { get; private set; } = string.Empty;

    public bool OldIsEnabled { get; private set; }

    public bool NewIsEnabled { get; private set; }

    public string Reason { get; private set; } = string.Empty;

    public string ChangedBy { get; private set; } = string.Empty;

    public string ApprovedBy { get; private set; } = string.Empty;

    public DateTimeOffset ChangedAtUtc { get; private set; }

    public static ModuleToggleAuditLog Create(
        string moduleKey,
        bool oldIsEnabled,
        bool newIsEnabled,
        string reason,
        string changedBy,
        string approvedBy,
        DateTimeOffset changedAtUtc)
    {
        if (string.IsNullOrWhiteSpace(moduleKey))
            throw new ArgumentException("ModuleKey is required.", nameof(moduleKey));

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Reason is required.", nameof(reason));

        if (string.IsNullOrWhiteSpace(changedBy))
            throw new ArgumentException("ChangedBy is required.", nameof(changedBy));

        if (string.IsNullOrWhiteSpace(approvedBy))
            throw new ArgumentException("ApprovedBy is required.", nameof(approvedBy));

        return new ModuleToggleAuditLog
        {
            ModuleKey = moduleKey.Trim(),
            OldIsEnabled = oldIsEnabled,
            NewIsEnabled = newIsEnabled,
            Reason = reason.Trim(),
            ChangedBy = changedBy.Trim(),
            ApprovedBy = approvedBy.Trim(),
            ChangedAtUtc = changedAtUtc
        };
    }
}
