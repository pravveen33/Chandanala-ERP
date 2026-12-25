using Chandanala.ERP.Domain.Common.Base;

namespace Chandanala.ERP.Domain.Compliance.Entities;

public sealed class ComplianceAuditEvent : BaseEntity
{
    private ComplianceAuditEvent()
    {
    }

    public DateTimeOffset OccurredAtUtc { get; private set; }

    public Guid ActorUserId { get; private set; }

    public string ActorRole { get; private set; } = string.Empty;

    public string Plane { get; private set; } = string.Empty;

    public string EntityType { get; private set; } = string.Empty;

    public string EntityId { get; private set; } = string.Empty;

    public string Action { get; private set; } = string.Empty;

    public string? PreviousStateJson { get; private set; }

    public string? NewStateJson { get; private set; }

    public string? Reason { get; private set; }

    public Guid? ApprovedByUserId { get; private set; }

    public string? EvidenceReference { get; private set; }

    public static ComplianceAuditEvent Create(
        DateTimeOffset occurredAtUtc,
        Guid actorUserId,
        string actorRole,
        string plane,
        string entityType,
        string entityId,
        string action,
        string? previousStateJson = null,
        string? newStateJson = null,
        string? reason = null,
        Guid? approvedByUserId = null,
        string? evidenceReference = null)
    {
        if (actorUserId == Guid.Empty)
            throw new ArgumentException("ActorUserId is required.", nameof(actorUserId));

        if (string.IsNullOrWhiteSpace(actorRole))
            throw new ArgumentException("ActorRole is required.", nameof(actorRole));

        if (string.IsNullOrWhiteSpace(plane))
            throw new ArgumentException("Plane is required.", nameof(plane));

        if (string.IsNullOrWhiteSpace(entityType))
            throw new ArgumentException("EntityType is required.", nameof(entityType));

        if (string.IsNullOrWhiteSpace(entityId))
            throw new ArgumentException("EntityId is required.", nameof(entityId));

        if (string.IsNullOrWhiteSpace(action))
            throw new ArgumentException("Action is required.", nameof(action));

        return new ComplianceAuditEvent
        {
            OccurredAtUtc = occurredAtUtc,
            ActorUserId = actorUserId,
            ActorRole = actorRole.Trim(),
            Plane = plane.Trim(),
            EntityType = entityType.Trim(),
            EntityId = entityId.Trim(),
            Action = action.Trim(),
            PreviousStateJson = string.IsNullOrWhiteSpace(previousStateJson) ? null : previousStateJson,
            NewStateJson = string.IsNullOrWhiteSpace(newStateJson) ? null : newStateJson,
            Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim(),
            ApprovedByUserId = approvedByUserId,
            EvidenceReference = string.IsNullOrWhiteSpace(evidenceReference) ? null : evidenceReference.Trim()
        };
    }
}
