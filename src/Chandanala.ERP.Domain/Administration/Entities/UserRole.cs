using Chandanala.ERP.Domain.Common.Base;
namespace Chandanala.ERP.Domain.Administration.Entities;

public sealed class UserRole : AuditableEntity
{
    private UserRole() { }
    public Guid UserId { get; private set; }
    public Guid RoleId { get; private set; }
    public bool IsActive { get; private set; } = true;
    public static UserRole Create(Guid userId, Guid roleId, bool isActive = true)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("UserId is required.", nameof(userId));
        if (roleId == Guid.Empty)
            throw new ArgumentException("RoleId is required.", nameof(roleId));
        return new UserRole
        {
            UserId = userId,
            RoleId = roleId,
            IsActive = isActive
        };
    }
    public void Activate() => IsActive = true;
    public void Deactivate() => IsActive = false;
}
