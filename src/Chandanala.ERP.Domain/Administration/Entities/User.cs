using Chandanala.ERP.Domain.Common.Base;
namespace Chandanala.ERP.Domain.Administration.Entities;

public sealed class User : AuditableEntity
{
    private User() { }
    public string Username { get; private set; } = string.Empty;
    public string PasswordHash { get; private set; } = string.Empty;
    public bool IsActive { get; private set; } = true;
    public static User Create(string username, string passwordHash, bool isActive = true)
    {
        if (string.IsNullOrWhiteSpace(username))
            throw new ArgumentException("Username is required.", nameof(username));
        if (string.IsNullOrWhiteSpace(passwordHash))
            throw new ArgumentException("Password hash is required.", nameof(passwordHash));
        return new User
        {
            Username = username.Trim(),
            PasswordHash = passwordHash,
            IsActive = isActive
        };
    }
    public void UpdatePasswordHash(string passwordHash)
    {
        if (string.IsNullOrWhiteSpace(passwordHash))
            throw new ArgumentException("Password hash is required.", nameof(passwordHash));
        PasswordHash = passwordHash;
    }
    public void Activate() => IsActive = true;
    public void Deactivate() => IsActive = false;
}
