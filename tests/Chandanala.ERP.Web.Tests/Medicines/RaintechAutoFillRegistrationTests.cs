using System.Text;
using Chandanala.ERP.Application.Mdm;
using Chandanala.ERP.Application.Medicines.Services;
using Chandanala.ERP.Web.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Chandanala.ERP.Web.Tests.Medicines;

public sealed class RaintechAutoFillRegistrationTests
{
    [Fact]
    public void AddRaintechAutoFillProvider_EmptyPath_IsSafeNoOp()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [RaintechAutoFillRegistration.ExportPathConfigKey] = ""
            })
            .Build();

        var services = new ServiceCollection();
        services.AddRaintechAutoFillProvider(config);

        using var provider = services.BuildServiceProvider();
        Assert.Empty(provider.GetServices<IMedicineAutoFillProvider>());
    }

    [Fact]
    public void AddRaintechAutoFillProvider_MissingDirectory_DoesNotThrowAndRegistersNothing()
    {
        var missingPath = Path.Combine(Path.GetTempPath(), $"missing-raintech-{Guid.NewGuid():N}");
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [RaintechAutoFillRegistration.ExportPathConfigKey] = missingPath
            })
            .Build();

        var services = new ServiceCollection();
        services.AddRaintechAutoFillProvider(config);

        using var provider = services.BuildServiceProvider();
        Assert.Empty(provider.GetServices<IMedicineAutoFillProvider>());
    }

    [Fact]
    public async Task AddRaintechAutoFillProvider_ValidFiscalYearFolder_RegistersReadOnlyRaintechDraftProvider()
    {
        var root = Path.Combine(Path.GetTempPath(), $"raintech-di-{Guid.NewGuid():N}");
        var fyDir = Path.Combine(root, "FY2025-26");
        Directory.CreateDirectory(fyDir);

        try
        {
            File.WriteAllText(
                Path.Combine(fyDir, RaintechProductCatalogDraftMapper.DefaultPurchaseDetailsFileName),
                "ProductID,ProductName,CGSTPer,SGSTPer\nRT-9,Dolo 650,6,6\n",
                new UTF8Encoding(false));

            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    [RaintechAutoFillRegistration.ExportPathConfigKey] = root
                })
                .Build();

            var services = new ServiceCollection();
            services.AddRaintechAutoFillProvider(config);

            using var provider = services.BuildServiceProvider();
            var resolved = Assert.Single(provider.GetServices<IMedicineAutoFillProvider>());
            Assert.IsType<RaintechDraftAutoFillProvider>(resolved);

            var hits = await resolved.SearchAsync("Dolo");
            var hit = Assert.Single(hits);
            Assert.Equal("Dolo 650", hit.ProductName);
            Assert.Equal(12m, hit.GstPercent);
            Assert.Equal("FY2025-26", hit.SourceFiscalYear);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
