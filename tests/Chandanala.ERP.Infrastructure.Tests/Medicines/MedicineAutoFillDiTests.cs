using Chandanala.ERP.Application;
using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Application.Mdm;
using Chandanala.ERP.Application.Medicines.Services;
using Chandanala.ERP.Infrastructure;
using Chandanala.ERP.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chandanala.ERP.Infrastructure.Tests.Medicines;

public sealed class MedicineAutoFillDiTests
{
    private const string DummyConnectionString =
        "Host=localhost;Database=chandanala_test;Username=test;Password=test";

    [Fact]
    public void DependencyInjection_ResolvesLocalCatalogMedicineAutoFillProviderByDefault()
    {
        var services = new ServiceCollection();
        services.AddDbContext<CatalogDbContext>(options => options.UseNpgsql(DummyConnectionString));
        services.AddScoped<ICatalogDbContext>(sp => sp.GetRequiredService<CatalogDbContext>());
        services.AddInfrastructure();
        services.AddApplication();

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        var resolved = scope.ServiceProvider.GetRequiredService<IMedicineAutoFillProvider>();
        Assert.IsType<LocalCatalogMedicineAutoFillProvider>(resolved);
        Assert.Equal(LocalCatalogMedicineAutoFillProvider.DefaultProviderName, resolved.ProviderName);
    }

    [Fact]
    public void DependencyInjection_SupportsMergingRaintechDraftProviderWithoutReplacingLocalCatalog()
    {
        var services = new ServiceCollection();
        services.AddDbContext<CatalogDbContext>(options => options.UseNpgsql(DummyConnectionString));
        services.AddScoped<ICatalogDbContext>(sp => sp.GetRequiredService<CatalogDbContext>());
        services.AddInfrastructure();
        services.AddApplication();
        services.AddSingleton<IMedicineAutoFillProvider>(new RaintechDraftAutoFillProvider(
            [new RaintechProductCatalogDraft("RT-1", "Dolo 650", "30049099", "Micro Labs", 12m, "1*15", "FY2025-26", "Purchase_Details.csv")]));

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        var all = scope.ServiceProvider.GetServices<IMedicineAutoFillProvider>().ToList();
        Assert.Contains(all, p => p is LocalCatalogMedicineAutoFillProvider);
        Assert.Contains(all, p => p is RaintechDraftAutoFillProvider);
    }
}
