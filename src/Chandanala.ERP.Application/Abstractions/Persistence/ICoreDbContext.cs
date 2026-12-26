using Chandanala.ERP.Domain.Administration.Entities;
using Chandanala.ERP.Domain.Customers.Entities;
using Microsoft.EntityFrameworkCore;
namespace Chandanala.ERP.Application.Abstractions.Persistence;

public interface ICoreDbContext
{
    DbSet<Customer> Customers { get; }
    DbSet<User> Users { get; }
    DbSet<Role> Roles { get; }
    DbSet<UserRole> UserRoles { get; }
    DbSet<AuditLog> AuditLogs { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
