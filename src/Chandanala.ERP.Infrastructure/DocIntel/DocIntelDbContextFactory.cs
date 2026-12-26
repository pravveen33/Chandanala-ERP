using Chandanala.ERP.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Chandanala.ERP.Infrastructure.DocIntel;

public sealed class DocIntelDbContextFactory : IDesignTimeDbContextFactory<DocIntelDbContext>
{
    public DocIntelDbContext CreateDbContext(string[] args)
    {
        var connectionString = DesignTimeConnectionResolver.ResolveDefaultConnection();
        var optionsBuilder = new DbContextOptionsBuilder<DocIntelDbContext>();
        optionsBuilder.UseNpgsql(connectionString);
        return new DocIntelDbContext(optionsBuilder.Options);
    }
}
