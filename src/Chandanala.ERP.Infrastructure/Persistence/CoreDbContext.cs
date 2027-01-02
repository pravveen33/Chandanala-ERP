using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Domain.Administration.Entities;
using Chandanala.ERP.Domain.Core;
using Chandanala.ERP.Domain.Customers.Entities;
using Chandanala.ERP.Domain.Mdm;
using Chandanala.ERP.Domain.MedicineKnowledge.Entities;
using Chandanala.ERP.Infrastructure.Persistence.Configurations;
using Chandanala.ERP.Infrastructure.Persistence.Configurations.Administration;
using Chandanala.ERP.Infrastructure.Persistence.Configurations.Core;
using Chandanala.ERP.Infrastructure.Persistence.Configurations.Customers;
using Chandanala.ERP.Infrastructure.Persistence.Configurations.Mdm;
using Microsoft.EntityFrameworkCore;
namespace Chandanala.ERP.Infrastructure.Persistence;

public sealed class CoreDbContext : DbContext, ICoreDbContext
{
    public CoreDbContext(DbContextOptions<CoreDbContext> options)
        : base(options)
    {
    }
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<MedicineKnowledge> MedicineKnowledge => Set<MedicineKnowledge>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<ModuleToggle> ModuleToggles => Set<ModuleToggle>();
    public DbSet<ModuleToggleAuditLog> ModuleToggleAuditLogs => Set<ModuleToggleAuditLog>();
    public DbSet<PrintConfiguration> PrintConfigurations => Set<PrintConfiguration>();
    public DbSet<PrinterProfile> PrinterProfiles => Set<PrinterProfile>();
    public DbSet<OrganizationProfile> OrganizationProfiles => Set<OrganizationProfile>();
    public DbSet<StoreSettings> StoreSettings => Set<StoreSettings>();
    public DbSet<ExternalEntityReference> ExternalEntityReferences => Set<ExternalEntityReference>();
    public DbSet<MdmReconciliationException> MdmReconciliationExceptions => Set<MdmReconciliationException>();
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfiguration(new CustomerConfiguration());
        modelBuilder.ApplyConfiguration(new MedicineKnowledgeConfiguration());
        modelBuilder.ApplyConfiguration(new UserConfiguration());
        modelBuilder.ApplyConfiguration(new RoleConfiguration());
        modelBuilder.ApplyConfiguration(new UserRoleConfiguration());
        modelBuilder.ApplyConfiguration(new AuditLogConfiguration());
        modelBuilder.ApplyConfiguration(new ModuleToggleConfiguration());
        modelBuilder.ApplyConfiguration(new ModuleToggleAuditLogConfiguration());
        modelBuilder.ApplyConfiguration(new PrintConfigurationConfiguration());
        modelBuilder.ApplyConfiguration(new PrinterProfileConfiguration());
        modelBuilder.ApplyConfiguration(new OrganizationProfileConfiguration());
        modelBuilder.ApplyConfiguration(new StoreSettingsConfiguration());
        modelBuilder.ApplyConfiguration(new ExternalEntityReferenceConfiguration());
        modelBuilder.ApplyConfiguration(new MdmReconciliationExceptionConfiguration());
    }
}
