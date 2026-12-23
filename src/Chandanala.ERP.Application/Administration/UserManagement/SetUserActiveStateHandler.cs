using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Domain.Administration.Entities;
using Microsoft.EntityFrameworkCore;
namespace Chandanala.ERP.Application.Administration.UserManagement;

public sealed class SetUserActiveStateHandler
{
    private readonly ICoreDbContext _core;
    public SetUserActiveStateHandler(ICoreDbContext core)
    {
        _core = core;
    }
    public async Task<bool> HandleAsync(
        SetUserActiveStateCommand command,
        CancellationToken cancellationToken = default)
    {
        var user = await _core.Users
            .FirstOrDefaultAsync(u => u.Id == command.UserId, cancellationToken);
        if (user is null)
            return false;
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
                details: $"Set user '{user.Username}' IsActive={command.IsActive}.",
                performedBy: command.PerformedBy),
            cancellationToken);
        await _core.SaveChangesAsync(cancellationToken);
        return true;
    }
}
