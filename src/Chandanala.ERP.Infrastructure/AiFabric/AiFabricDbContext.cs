using Chandanala.ERP.Application.AiFabric;
using Chandanala.ERP.Domain.AiFabric.Entities;
using Microsoft.EntityFrameworkCore;

namespace Chandanala.ERP.Infrastructure.AiFabric;

public sealed class AiFabricDbContext : DbContext, IAiFabricDbContext
{
    public AiFabricDbContext(DbContextOptions<AiFabricDbContext> options)
        : base(options)
    {
    }

    public DbSet<AiUsageRecord> UsageRecords => Set<AiUsageRecord>();

    public DbSet<AiModelRegistryEntry> ModelRegistry => Set<AiModelRegistryEntry>();

    public DbSet<AiBudgetPolicy> BudgetPolicies => Set<AiBudgetPolicy>();

    public DbSet<AiPromptTemplate> PromptTemplates => Set<AiPromptTemplate>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(AiFabricDbContext).Assembly,
            type => type.Namespace?.Contains(".AiFabric.Configurations") == true);
    }
}
