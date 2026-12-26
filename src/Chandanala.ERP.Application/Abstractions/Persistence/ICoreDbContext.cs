using Chandanala.ERP.Domain.Administration.Entities;
using Chandanala.ERP.Domain.Core;
using Microsoft.EntityFrameworkCore;
namespace Chandanala.ERP.Application.Abstractions.Persistence;

public interface ICoreDbContext
{
    DbSet<User> Users { get; }
    DbSet<Role> Roles { get; }
    DbSet<UserRole> UserRoles { get; }
    DbSet<AuditLog> AuditLogs { get; }
    DbSet<ModuleToggle> ModuleToggles { get; }
    DbSet<ModuleToggleAuditLog> ModuleToggleAuditLogs { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
