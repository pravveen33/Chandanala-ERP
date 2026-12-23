using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Domain.Administration.Entities;
using Microsoft.EntityFrameworkCore;
namespace Chandanala.ERP.Application.Administration.UserManagement;

public sealed class SaveUserHandler
{
    private readonly ICoreDbContext _core;
    public SaveUserHandler(ICoreDbContext core)
    {
        _core = core;
    }
    public async Task<Guid> HandleAsync(
        SaveUserCommand command,
        CancellationToken cancellationToken = default)
    {
        if (command.Id is null)
        {
            var normalizedUsername = (command.Username ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(normalizedUsername))
                throw new ArgumentException("Username is required.");
            if (string.IsNullOrWhiteSpace(command.PasswordHash))
                throw new ArgumentException("Password hash is required for a new user.");
            var exists = await _core.Users
                .AsNoTracking()
                .AnyAsync(u => u.Username == normalizedUsername, cancellationToken);
            if (exists)
                throw new InvalidOperationException($"A user named '{normalizedUsername}' already exists.");
            var user = User.Create(normalizedUsername, command.PasswordHash, command.IsActive);
            await _core.Users.AddAsync(user, cancellationToken);
            await _core.AuditLogs.AddAsync(
                AuditLog.Create(
                    module: "User Management",
                    entityName: "User",
                    entityId: user.Id.ToString(),
                    action: AuditActions.Create,
                    details: $"Created user '{user.Username}' (IsActive={user.IsActive}).",
                    performedBy: command.PerformedBy),
                cancellationToken);
            await _core.SaveChangesAsync(cancellationToken);
            return user.Id;
        }
        else
        {
            var user = await _core.Users
                .FirstOrDefaultAsync(u => u.Id == command.Id.Value, cancellationToken)
                ?? throw new KeyNotFoundException($"User '{command.Id.Value}' was not found.");
            if (!string.IsNullOrWhiteSpace(command.PasswordHash))
            {
                user.UpdatePasswordHash(command.PasswordHash);
            }
            if (command.IsActive)
                user.Activate();
            else
                user.Deactivate();
            await _core.AuditLogs.AddAsync(
                AuditLog.Create(
                    module: "User Management",
                    entityName: "User",
                    entityId: user.Id.ToString(),
                    action: AuditActions.Update,
                    details: $"Updated user '{user.Username}' (IsActive={user.IsActive}, PasswordChanged={!string.IsNullOrWhiteSpace(command.PasswordHash)}).",
                    performedBy: command.PerformedBy),
                cancellationToken);
            await _core.SaveChangesAsync(cancellationToken);
            return user.Id;
        }
    }
}
