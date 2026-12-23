using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Domain.Administration.Entities;
using Microsoft.EntityFrameworkCore;
namespace Chandanala.ERP.Application.Administration.UserManagement;

public sealed class AssignUserRolesHandler
{
    private readonly ICoreDbContext _core;
    public AssignUserRolesHandler(ICoreDbContext core)
    {
        _core = core;
    }
    public async Task<bool> HandleAsync(
        AssignUserRolesCommand command,
        CancellationToken cancellationToken = default)
    {
        var userExists = await _core.Users
            .AsNoTracking()
            .AnyAsync(u => u.Id == command.UserId, cancellationToken);
        if (!userExists)
            return false;
        var requestedIds = command.RoleIds.ToHashSet();
        var existingAssignments = await _core.UserRoles
            .Where(ur => ur.UserId == command.UserId)
            .ToListAsync(cancellationToken);
        foreach (var assignment in existingAssignments)
        {
            if (requestedIds.Contains(assignment.RoleId))
                assignment.Activate();
            else
                assignment.Deactivate();
        }
        var existingRoleIds = existingAssignments.Select(a => a.RoleId).ToHashSet();
        foreach (var newRoleId in requestedIds.Except(existingRoleIds))
        {
            await _core.UserRoles.AddAsync(
                UserRole.Create(command.UserId, newRoleId, isActive: true),
                cancellationToken);
        }
        await _core.AuditLogs.AddAsync(
            AuditLog.Create(
                module: "User Management",
                entityName: "UserRole",
                entityId: command.UserId.ToString(),
                action: AuditActions.Update,
                details: $"Assigned {requestedIds.Count} active role(s) to user '{command.UserId}'.",
                performedBy: command.PerformedBy),
            cancellationToken);
        await _core.SaveChangesAsync(cancellationToken);
        return true;
    }
}
