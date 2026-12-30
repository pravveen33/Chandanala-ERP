using Chandanala.ERP.Infrastructure.Persistence;
using ChandanalaCore.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Chandanala.ERP.Infrastructure.Tests;

public sealed class StockLedgerEntryModelTests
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
    public void OperationsDbContext_RegistersStockLedgerEntryInOperationsSchemaWithPrimaryKeyAndXminToken()
    {
        var model = BuildOperationsModel();
        var entity = model.FindEntityType(typeof(StockLedgerEntry));

        Assert.NotNull(entity);
        Assert.Equal("stock_ledger_entries", entity!.GetTableName());
        Assert.Equal("operations", entity.GetSchema());

        var pk = entity.FindPrimaryKey();
        Assert.NotNull(pk);
        Assert.Single(pk!.Properties);
        Assert.Equal(nameof(StockLedgerEntry.EntryId), pk.Properties[0].Name);

        var rowVersion = entity.FindProperty(nameof(StockLedgerEntry.RowVersion));
        Assert.NotNull(rowVersion);
        Assert.Equal("xmin", rowVersion!.GetColumnName());
        Assert.Equal("xid", rowVersion.GetColumnType());
        Assert.True(rowVersion.IsConcurrencyToken);
    }

    [Fact]
    public void OperationsDbContext_ConfiguresTabletColumnsEnumStringAndCompositeIndex()
    {
        var model = BuildOperationsModel();
        var entity = model.FindEntityType(typeof(StockLedgerEntry))!;

        var tabletsPerStrip = entity.FindProperty(nameof(StockLedgerEntry.TabletsPerStrip));
        var deltaTablets = entity.FindProperty(nameof(StockLedgerEntry.DeltaTablets));
        var movementType = entity.FindProperty(nameof(StockLedgerEntry.Type));
        var batchNumber = entity.FindProperty(nameof(StockLedgerEntry.BatchNumber));
        var referenceDocNo = entity.FindProperty(nameof(StockLedgerEntry.ReferenceDocNo));

        Assert.NotNull(tabletsPerStrip);
        Assert.False(tabletsPerStrip!.IsNullable);
        Assert.NotNull(deltaTablets);
        Assert.False(deltaTablets!.IsNullable);

        Assert.NotNull(movementType);
        Assert.False(movementType!.IsNullable);
        Assert.Equal(32, movementType.GetMaxLength());
        Assert.Equal("character varying(32)", movementType.GetColumnType());
        Assert.Equal(typeof(string), movementType.GetProviderClrType());

        Assert.Equal(60, batchNumber!.GetMaxLength());
        Assert.Equal(80, referenceDocNo!.GetMaxLength());

        var compositeIndex = entity.GetIndexes()
            .FirstOrDefault(i => i.Properties.Select(p => p.Name).SequenceEqual(
                [nameof(StockLedgerEntry.ProductId), nameof(StockLedgerEntry.BatchNumber), nameof(StockLedgerEntry.CreatedAtUtc)]));
        Assert.NotNull(compositeIndex);
    }

    [Fact]
    public void OperationsDbContext_MapsOwnedComplianceSnapshotColumns()
    {
        var model = BuildOperationsModel();
        var entity = model.FindEntityType(typeof(StockLedgerEntry))!;
        var nav = entity.FindNavigation(nameof(StockLedgerEntry.ComplianceSnapshot));

        Assert.NotNull(nav);
        Assert.True(nav!.TargetEntityType.IsOwned());

        var owned = nav.TargetEntityType;
        var tableId = StoreObjectIdentifier.Table("stock_ledger_entries", "operations");
        Assert.Equal("SnapshotHsnCode", owned.FindProperty(nameof(DrugComplianceMeta.HsnCode))!.GetColumnName(tableId));
        Assert.Equal("SnapshotScheduleCategory", owned.FindProperty(nameof(DrugComplianceMeta.ScheduleCategory))!.GetColumnName(tableId));
        Assert.Equal("SnapshotStorageType", owned.FindProperty(nameof(DrugComplianceMeta.StorageType))!.GetColumnName(tableId));
        Assert.Equal("SnapshotRequiresPrescription", owned.FindProperty(nameof(DrugComplianceMeta.RequiresPrescription))!.GetColumnName(tableId));
        Assert.Equal("SnapshotIndexSource", owned.FindProperty(nameof(DrugComplianceMeta.IndexSource))!.GetColumnName(tableId));
    }
}
