namespace Chandanala.ERP.Domain.Administration.Entities;

public sealed class AuditLog
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public string Module { get; private set; } = string.Empty;
    public string EntityName { get; private set; } = string.Empty;
    public string EntityId { get; private set; } = string.Empty;
    public string Action { get; private set; } = string.Empty;
    public string? Details { get; private set; }
    public string PerformedBy { get; private set; } = "System";
    public DateTime PerformedOn { get; private set; } = DateTime.UtcNow;
    private AuditLog() { }
    public static AuditLog Create(
        string module,
        string entityName,
        string entityId,
        string action,
        string? details = null,
        string performedBy = "System")
    {
        return new AuditLog
        {
            Id = Guid.NewGuid(),
            Module = module.Trim(),
            EntityName = entityName.Trim(),
            EntityId = entityId.Trim(),
            Action = action.Trim(),
            Details = string.IsNullOrWhiteSpace(details) ? null : details.Trim(),
            PerformedBy = string.IsNullOrWhiteSpace(performedBy) ? "System" : performedBy.Trim(),
            PerformedOn = DateTime.UtcNow
        };
    }
}
public static class AuditActions
{
    public const string Create = "Create";
    public const string Update = "Update";
    public const string Cancel = "Cancel";
    public const string Delete = "Delete";
}
