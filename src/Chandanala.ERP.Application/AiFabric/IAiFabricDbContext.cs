using Chandanala.ERP.Domain.AiFabric.Entities;
using Microsoft.EntityFrameworkCore;

namespace Chandanala.ERP.Application.AiFabric;

public interface IAiFabricDbContext
{
    DbSet<AiUsageRecord> UsageRecords { get; }

    DbSet<AiModelRegistryEntry> ModelRegistry { get; }

    DbSet<AiBudgetPolicy> BudgetPolicies { get; }

    DbSet<AiPromptTemplate> PromptTemplates { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
