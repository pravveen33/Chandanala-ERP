using Chandanala.ERP.Application.Abstractions.Persistence;
using Microsoft.EntityFrameworkCore;
namespace Chandanala.ERP.Application.Administration.UserManagement;

public sealed class GetUsersAndRoleMatrixHandler
{
    private readonly ICoreDbContext _core;
    public GetUsersAndRoleMatrixHandler(ICoreDbContext core)
    {
        _core = core;
    }
    public async Task<UsersAndRoleMatrixDto> HandleAsync(
        CancellationToken cancellationToken = default)
    {
        var roles = await _core.Roles
            .AsNoTracking()
            .OrderBy(r => r.Name)
            .Select(r => new RoleDto(r.Id, r.Name, r.Description, r.IsActive))
            .ToListAsync(cancellationToken);
        var activeUserRoles = await _core.UserRoles
            .AsNoTracking()
            .Where(ur => ur.IsActive)
            .Select(ur => new { ur.UserId, ur.RoleId })
            .ToListAsync(cancellationToken);
        var roleLookup = activeUserRoles
            .GroupBy(ur => ur.UserId)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<Guid>)g.Select(x => x.RoleId).ToList());
        var rawUsers = await _core.Users
            .AsNoTracking()
            .OrderBy(u => u.Username)
            .Select(u => new { u.Id, u.Username, u.IsActive })
            .ToListAsync(cancellationToken);
        var users = rawUsers
            .Select(u => new UserDto(
                u.Id,
                u.Username,
                u.IsActive,
                roleLookup.TryGetValue(u.Id, out var assigned) ? assigned : Array.Empty<Guid>()))
            .ToList();
        return new UsersAndRoleMatrixDto(users, roles);
    }
}
