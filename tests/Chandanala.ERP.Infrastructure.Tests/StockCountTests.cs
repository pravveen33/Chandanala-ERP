using Chandanala.ERP.Domain.Operations.Entities;
using Chandanala.ERP.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Chandanala.ERP.Infrastructure.Tests;

public sealed class StockCountTests
{
    private static readonly DateTime NowUtc = new(2026, 12, 30, 8, 0, 0, DateTimeKind.Utc);

    private static IModel BuildOperationsModel()
    {
        var options = new DbContextOptionsBuilder<OperationsDbContext>()
            .UseNpgsql("Host=localhost;Database=model_only;Username=postgres;Password=unused")
            .Options;

        using var db = new OperationsDbContext(options);
        return db.Model;
    }

    [Fact]
    public void AddItem_ComputesVarianceAndRejectsNegativeOrDuplicateBatch()
    {
        var count = StockCount.Create("CNT-0001", Guid.NewGuid(), "Monthly audit");
        var batchId = Guid.NewGuid();

        var item = count.AddItem(batchId, systemQuantity: 25, countedQuantity: 22);
        Assert.Equal(-3, item.VarianceQuantity);

        item.UpdateCountedQuantity(28);
        Assert.Equal(3, item.VarianceQuantity);

        Assert.Throws<InvalidOperationException>(() => count.AddItem(batchId, 25, 25));
        Assert.Throws<ArgumentOutOfRangeException>(() => count.AddItem(Guid.NewGuid(), -1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => item.UpdateCountedQuantity(-2));
    }

    [Fact]
    public void StateTransitions_EnforceDraftToInProgressToPendingApprovalToPosted_AndCancel()
    {
        var count = StockCount.Create("CNT-0002", Guid.NewGuid());
        count.Start(NowUtc);
        Assert.Equal(StockCountStatus.InProgress, count.Status);
        Assert.Throws<InvalidOperationException>(count.SubmitForApproval);

        count.AddItem(Guid.NewGuid(), 10, 9);
        count.SubmitForApproval();
        Assert.Equal(StockCountStatus.PendingApproval, count.Status);
        Assert.Throws<InvalidOperationException>(() => count.Cancel(NowUtc.AddMinutes(5)));

        count.MarkPosted(NowUtc.AddMinutes(10));
        Assert.Equal(StockCountStatus.Posted, count.Status);
        Assert.NotNull(count.PostedAtUtc);
        Assert.Throws<InvalidOperationException>(() => count.Start(NowUtc.AddHours(1)));

        var draftCancelled = StockCount.Create("CNT-0003", Guid.NewGuid());
        draftCancelled.Cancel(NowUtc);
        Assert.Equal(StockCountStatus.Cancelled, draftCancelled.Status);

        var inProgressCancelled = StockCount.Create("CNT-0004", Guid.NewGuid());
        inProgressCancelled.Start(NowUtc);
        inProgressCancelled.Cancel(NowUtc.AddMinutes(5));
        Assert.Equal(StockCountStatus.Cancelled, inProgressCancelled.Status);
    }

    [Fact]
    public void OperationsDbContext_MapsStockCountTablesForeignKeysAndIndexes()
    {
        var model = BuildOperationsModel();
        var header = model.FindEntityType(typeof(StockCount))!;
        var item = model.FindEntityType(typeof(StockCountItem))!;

        Assert.Equal("stock_counts", header.GetTableName());
        Assert.Equal("operations", header.GetSchema());
        Assert.Equal("stock_count_items", item.GetTableName());
        Assert.Equal("operations", item.GetSchema());

        var statusProp = header.FindProperty(nameof(StockCount.Status))!;
        Assert.Equal("character varying(24)", statusProp.GetColumnType());
        Assert.Equal(typeof(string), statusProp.GetProviderClrType());
        Assert.Equal((StockCountStatus)(-1), statusProp.Sentinel);

        var rowVersion = header.FindProperty(nameof(StockCount.RowVersion))!;
        Assert.Equal("xmin", rowVersion.GetColumnName());
        Assert.Equal("xid", rowVersion.GetColumnType());
        Assert.True(rowVersion.IsConcurrencyToken);

        Assert.Null(item.FindProperty(nameof(StockCountItem.VarianceQuantity)));
        Assert.Contains(header.GetIndexes(), i => i.IsUnique && i.Properties.Count == 1 && i.Properties[0].Name == nameof(StockCount.CountNumber));
        Assert.Contains(header.GetForeignKeys(), fk => fk.Properties.Count == 1 && fk.Properties[0].Name == nameof(StockCount.LocationId) && fk.DeleteBehavior == DeleteBehavior.Restrict);
        Assert.Contains(item.GetForeignKeys(), fk => fk.Properties.Count == 1 && fk.Properties[0].Name == nameof(StockCountItem.BatchId) && fk.DeleteBehavior == DeleteBehavior.Restrict);
        Assert.Contains(item.GetForeignKeys(), fk => fk.Properties.Count == 1 && fk.Properties[0].Name == nameof(StockCountItem.StockCountId) && fk.DeleteBehavior == DeleteBehavior.Restrict);
        Assert.Contains(item.GetIndexes(), i => i.IsUnique && i.Properties.Select(p => p.Name).SequenceEqual([nameof(StockCountItem.StockCountId), nameof(StockCountItem.BatchId)]));
    }
}
