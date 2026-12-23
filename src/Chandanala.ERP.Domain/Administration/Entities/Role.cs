using Chandanala.ERP.Domain.Common.Base;
namespace Chandanala.ERP.Domain.Administration.Entities;

public sealed class Role : AuditableEntity
{
    private Role() { }
    public string Name { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public bool IsActive { get; private set; } = true;
    public static Role Create(string name, string description = "", bool isActive = true)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Role name is required.", nameof(name));
        return new Role
        {
            Name = name.Trim(),
            Description = description?.Trim() ?? string.Empty,
            IsActive = isActive
        };
    }
    public void Update(string name, string description, bool isActive)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Role name is required.", nameof(name));
        Name = name.Trim();
        Description = description?.Trim() ?? string.Empty;
        IsActive = isActive;
    }
}
