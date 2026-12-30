using Chandanala.ERP.Domain.Medicines.Entities;
using Chandanala.ERP.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Chandanala.ERP.Infrastructure.Tests;

public sealed class MedicineProductChannelTests
{
    private static IModel BuildCatalogModel()
    {
        var options = new DbContextOptionsBuilder<CatalogDbContext>()
            .UseNpgsql("Host=localhost;Database=model_only;Username=postgres;Password=unused")
            .Options;

        using var db = new CatalogDbContext(options);
        return db.Model;
    }

    [Fact]
    public void Medicine_Create_DefaultsBothRetailAndDistributionChannelsEnabled()
    {
        var med = Medicine.Create("MED-000001", "Dolo 650", "Paracetamol");

        Assert.True(med.AllowRetailSale);
        Assert.True(med.AllowDistributionSale);
        Assert.True(med.IsAllowedForChannel(isRetail: true));
        Assert.True(med.IsAllowedForChannel(isRetail: false));
    }

    [Fact]
    public void Medicine_UpdateChannels_RestrictsToRetailOnlyOrDistributionOnly()
    {
        var med = Medicine.Create("MED-000002", "Clinic Pack", "Amoxicillin");

        med.UpdateChannels(allowRetailSale: true, allowDistributionSale: false);
        Assert.True(med.IsAllowedForChannel(isRetail: true));
        Assert.False(med.IsAllowedForChannel(isRetail: false));

        med.UpdateChannels(allowRetailSale: false, allowDistributionSale: true);
        Assert.False(med.IsAllowedForChannel(isRetail: true));
        Assert.True(med.IsAllowedForChannel(isRetail: false));
    }

    [Fact]
    public void CatalogDbContext_ConfiguresChannelColumnsWithTrueDefaultAndTrueSentinel()
    {
        var model = BuildCatalogModel();
        var entity = model.FindEntityType(typeof(Medicine))!;

        var retailProp = entity.FindProperty(nameof(Medicine.AllowRetailSale));
        var distProp = entity.FindProperty(nameof(Medicine.AllowDistributionSale));

        Assert.NotNull(retailProp);
        Assert.False(retailProp!.IsNullable);
        Assert.Equal(true, retailProp.GetDefaultValue());
        Assert.Equal(true, retailProp.Sentinel);

        Assert.NotNull(distProp);
        Assert.False(distProp!.IsNullable);
        Assert.Equal(true, distProp.GetDefaultValue());
        Assert.Equal(true, distProp.Sentinel);
    }
}
