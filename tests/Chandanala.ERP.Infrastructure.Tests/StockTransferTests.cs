using Chandanala.ERP.Domain.Operations.Entities;
using Chandanala.ERP.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Chandanala.ERP.Infrastructure.Tests;

public sealed class StockTransferTests
{
    private static readonly DateTime NowUtc = new(2026, 12, 30, 7, 0, 0, DateTimeKind.Utc);

    private static IModel BuildOperationsModel()
    {
        var options = new DbContextOptionsBuilder<OperationsDbContext>()
            .UseNpgsql("Host=localhost;Database=model_only;Username=postgres;Password=unused")
            .Options;

        using var db = new OperationsDbContext(options);
        return db.Model;
    }

    [Fact]
    public void Create_RejectsSameLocationAndDispatchRequiresLines()
    {
        var sameLocation = Guid.NewGuid();
        Assert.Throws<ArgumentException>(() =>
            StockTransfer.Create("TRN-0001", sameLocation, sameLocation));

        var transfer = StockTransfer.Create("TRN-0001", Guid.NewGuid(), Guid.NewGuid());
        Assert.Equal(StockTransferStatus.Draft, transfer.Status);
        Assert.Throws<InvalidOperationException>(() => transfer.Dispatch(NowUtc));
        Assert.Throws<ArgumentOutOfRangeException>(() => transfer.AddLine(Guid.NewGuid(), 0));
    }

    [Fact]
    public void StateTransitions_EnforceDraftToDispatchedToReceived_AndDraftToCancelled()
    {
        var transfer = StockTransfer.Create("TRN-0002", Guid.NewGuid(), Guid.NewGuid(), "Godown replenishment");
        var line = transfer.AddLine(Guid.NewGuid(), 20);

        transfer.Dispatch(NowUtc);
        Assert.Equal(StockTransferStatus.Dispatched, transfer.Status);
        Assert.NotNull(transfer.DispatchedAtUtc);
        Assert.Throws<InvalidOperationException>(() => transfer.Cancel(NowUtc.AddMinutes(5)));
        Assert.Throws<InvalidOperationException>(() => transfer.AddLine(Guid.NewGuid(), 5));

        line.RecordReceipt(8);
        Assert.Equal(8, line.ReceivedQuantity);
        Assert.Throws<InvalidOperationException>(() => line.RecordReceipt(13));

        transfer.MarkReceived(NowUtc.AddHours(1));
        Assert.Equal(StockTransferStatus.Received, transfer.Status);
        Assert.Equal(20, line.ReceivedQuantity);
        Assert.NotNull(transfer.ReceivedAtUtc);
        Assert.Throws<InvalidOperationException>(() => transfer.Dispatch(NowUtc.AddHours(2)));

        var cancelled = StockTransfer.Create("TRN-0003", Guid.NewGuid(), Guid.NewGuid());
        cancelled.Cancel(NowUtc);
        Assert.Equal(StockTransferStatus.Cancelled, cancelled.Status);
        Assert.NotNull(cancelled.CancelledAtUtc);
        Assert.Throws<InvalidOperationException>(() => cancelled.Dispatch(NowUtc.AddMinutes(5)));
    }

    [Fact]
    public void OperationsDbContext_MapsStockTransferTablesForeignKeysAndIndexes()
    {
        var model = BuildOperationsModel();
        var header = model.FindEntityType(typeof(StockTransfer))!;
        var line = model.FindEntityType(typeof(StockTransferLine))!;

        Assert.Equal("stock_transfers", header.GetTableName());
        Assert.Equal("operations", header.GetSchema());
        Assert.Equal("stock_transfer_lines", line.GetTableName());
        Assert.Equal("operations", line.GetSchema());

        var statusProp = header.FindProperty(nameof(StockTransfer.Status))!;
        Assert.Equal("character varying(24)", statusProp.GetColumnType());
        Assert.Equal(typeof(string), statusProp.GetProviderClrType());
        Assert.Equal((StockTransferStatus)(-1), statusProp.Sentinel);

        var rowVersion = header.FindProperty(nameof(StockTransfer.RowVersion))!;
        Assert.Equal("xmin", rowVersion.GetColumnName());
        Assert.Equal("xid", rowVersion.GetColumnType());
        Assert.True(rowVersion.IsConcurrencyToken);

        Assert.Contains(header.GetIndexes(), i => i.IsUnique && i.Properties.Count == 1 && i.Properties[0].Name == nameof(StockTransfer.TransferNumber));
        Assert.Contains(header.GetForeignKeys(), fk => fk.Properties.Count == 1 && fk.Properties[0].Name == nameof(StockTransfer.FromLocationId) && fk.DeleteBehavior == DeleteBehavior.Restrict);
        Assert.Contains(header.GetForeignKeys(), fk => fk.Properties.Count == 1 && fk.Properties[0].Name == nameof(StockTransfer.ToLocationId) && fk.DeleteBehavior == DeleteBehavior.Restrict);

        Assert.Contains(line.GetForeignKeys(), fk => fk.Properties.Count == 1 && fk.Properties[0].Name == nameof(StockTransferLine.BatchId) && fk.DeleteBehavior == DeleteBehavior.Restrict);
        Assert.Contains(line.GetForeignKeys(), fk => fk.Properties.Count == 1 && fk.Properties[0].Name == nameof(StockTransferLine.StockTransferId) && fk.DeleteBehavior == DeleteBehavior.Restrict);
        Assert.Contains(line.GetIndexes(), i => i.IsUnique && i.Properties.Select(p => p.Name).SequenceEqual([nameof(StockTransferLine.StockTransferId), nameof(StockTransferLine.BatchId)]));
    }
}
