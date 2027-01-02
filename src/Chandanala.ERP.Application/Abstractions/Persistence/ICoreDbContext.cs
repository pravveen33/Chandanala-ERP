using Chandanala.ERP.Domain.Administration.Entities;
using Chandanala.ERP.Domain.Core;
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
    DbSet<ModuleToggle> ModuleToggles { get; }
    DbSet<ModuleToggleAuditLog> ModuleToggleAuditLogs { get; }
    DbSet<PrintConfiguration> PrintConfigurations { get; }
    DbSet<PrinterProfile> PrinterProfiles { get; }
    DbSet<OrganizationProfile> OrganizationProfiles { get; }
    DbSet<StoreSettings> StoreSettings { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
