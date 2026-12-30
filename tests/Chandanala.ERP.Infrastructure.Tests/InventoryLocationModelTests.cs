using Chandanala.ERP.Domain.Operations.Entities;
using Chandanala.ERP.Infrastructure.Persistence;
using Chandanala.ERP.Infrastructure.Persistence.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Chandanala.ERP.Infrastructure.Tests;

public sealed class InventoryLocationModelTests
{
    private static IModel BuildOperationsModel()
    {
        var options = new DbContextOptionsBuilder<OperationsDbContext>()
            .UseNpgsql("Host=localhost;Database=model_only;Username=postgres;Password=unused")
            .Options;

        using var db = new OperationsDbContext(options);
        return db.Model;
    }

    [Fact]
    public void OperationsDbContext_MapsInventoryLocationHierarchyAndConstraints()
    {
        var model = BuildOperationsModel();
        var entity = model.FindEntityType(typeof(InventoryLocation));

        Assert.NotNull(entity);
        Assert.Equal("inventory_locations", entity!.GetTableName());
        Assert.Equal("operations", entity.GetSchema());

        var codeProp = entity.FindProperty(nameof(InventoryLocation.Code));
        Assert.NotNull(codeProp);
        Assert.Equal(50, codeProp!.GetMaxLength());
        var codeIndex = entity.GetIndexes()
            .FirstOrDefault(i => i.Properties.Count == 1 && i.Properties[0].Name == nameof(InventoryLocation.Code));
        Assert.NotNull(codeIndex);
        Assert.True(codeIndex!.IsUnique);

        var typeProp = entity.FindProperty(nameof(InventoryLocation.LocationType));
        Assert.NotNull(typeProp);
        Assert.Equal("character varying(24)", typeProp!.GetColumnType());
        Assert.Equal(typeof(string), typeProp.GetProviderClrType());

        var sellableProp = entity.FindProperty(nameof(InventoryLocation.IsRetailSellable));
        Assert.NotNull(sellableProp);
        Assert.False(sellableProp!.IsNullable);

        var rowVersion = entity.FindProperty(nameof(InventoryLocation.RowVersion));
        Assert.NotNull(rowVersion);
        Assert.Equal("xmin", rowVersion!.GetColumnName());
        Assert.Equal("xid", rowVersion.GetColumnType());
        Assert.True(rowVersion.IsConcurrencyToken);

        var parentFk = entity.GetForeignKeys()
            .FirstOrDefault(fk => fk.Properties.Count == 1 && fk.Properties[0].Name == nameof(InventoryLocation.ParentLocationId));
        Assert.NotNull(parentFk);
        Assert.Equal(typeof(InventoryLocation), parentFk!.PrincipalEntityType.ClrType);
        Assert.Equal(DeleteBehavior.Restrict, parentFk.DeleteBehavior);
    }

    [Fact]
    public void OperationsDbContext_MapsNullableBatchLocationIdForeignKeyToInventoryLocation()
    {
        var model = BuildOperationsModel();
        var batchEntity = model.FindEntityType(typeof(Batch))!;

        var locationIdProp = batchEntity.FindProperty(nameof(Batch.LocationId));
        Assert.NotNull(locationIdProp);
        Assert.True(locationIdProp!.IsNullable);

        var locationFk = batchEntity.GetForeignKeys()
            .FirstOrDefault(fk => fk.Properties.Count == 1 && fk.Properties[0].Name == nameof(Batch.LocationId));
        Assert.NotNull(locationFk);
        Assert.Equal(typeof(InventoryLocation), locationFk!.PrincipalEntityType.ClrType);
        Assert.Equal(DeleteBehavior.Restrict, locationFk.DeleteBehavior);

        var locationIndex = batchEntity.GetIndexes()
            .FirstOrDefault(i => i.Properties.Count == 1 && i.Properties[0].Name == nameof(Batch.LocationId));
        Assert.NotNull(locationIndex);
    }

    [Fact]
    public void InventoryLocationSeeder_DefaultLocationsAreDeterministicAndIdempotent()
    {
        var defaults = InventoryLocationSeeder.GetDefaultLocations();
        Assert.Equal(2, defaults.Count);

        var retail = Assert.Single(defaults, l => l.Code == InventoryLocationSeeder.DefaultRetailStoreCode);
        Assert.Equal(InventoryLocationType.Store, retail.LocationType);
        Assert.True(retail.IsRetailSellable);

        var godown = Assert.Single(defaults, l => l.Code == InventoryLocationSeeder.DefaultGodownCode);
        Assert.Equal(InventoryLocationType.Godown, godown.LocationType);
        Assert.False(godown.IsRetailSellable);

        var repeated = InventoryLocationSeeder.GetDefaultLocations();
        Assert.Equal(defaults.Select(l => (l.Id, l.Code)), repeated.Select(l => (l.Id, l.Code)));

        Assert.Empty(InventoryLocationSeeder.GetMissingLocations([InventoryLocationSeeder.DefaultRetailStoreCode, InventoryLocationSeeder.DefaultGodownCode]));
    }
}
