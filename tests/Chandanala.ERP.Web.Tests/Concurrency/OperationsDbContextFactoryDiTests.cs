using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chandanala.ERP.Web.Tests.Concurrency;

public sealed class OperationsDbContextFactoryDiTests
{
    private const string DummyConnectionString =
        "Host=localhost;Database=chandanala_test;Username=test;Password=test";

    [Fact]
    public async Task OperationsDbContextFactory_CreatesDistinctInstancesPerCaller_AndMatchesScopedInterface()
    {
        var services = new ServiceCollection();
        services.AddDbContextFactory<OperationsDbContext>(
            options => options.UseNpgsql(DummyConnectionString),
            ServiceLifetime.Scoped);
        services.AddScoped<OperationsDbContext>(
            sp => sp.GetRequiredService<IDbContextFactory<OperationsDbContext>>().CreateDbContext());
        services.AddScoped<IOperationsDbContext>(
            sp => sp.GetRequiredService<OperationsDbContext>());

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        var factory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<OperationsDbContext>>();
        var scopedPageContext = scope.ServiceProvider.GetRequiredService<IOperationsDbContext>();

        await using var layoutContext = await factory.CreateDbContextAsync();
        await using var secondLayoutContext = await factory.CreateDbContextAsync();

        Assert.NotSame(scopedPageContext, layoutContext);
        Assert.NotSame(layoutContext, secondLayoutContext);
    }
}
