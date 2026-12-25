using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Chandanala.ERP.Infrastructure.AiFabric;

public sealed class AiFabricDbContextFactory : IDesignTimeDbContextFactory<AiFabricDbContext>
{
    public AiFabricDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<AiFabricDbContext>();
        optionsBuilder.UseNpgsql("Host=localhost;Database=chandanala_erp;Username=postgres;Password=postgres");
        return new AiFabricDbContext(optionsBuilder.Options);
    }
}
