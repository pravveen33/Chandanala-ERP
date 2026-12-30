using Chandanala.ERP.Domain.Operations.Entities;
using Chandanala.ERP.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Chandanala.ERP.Infrastructure.Tests;

public sealed class StockReservationTests
{
    private static readonly DateTime NowUtc = new(2026, 12, 30, 6, 0, 0, DateTimeKind.Utc);

    private static IModel BuildOperationsModel()
    {
        var options = new DbContextOptionsBuilder<OperationsDbContext>()
            .UseNpgsql("Host=localhost;Database=model_only;Username=postgres;Password=unused")
            .Options;

        using var db = new OperationsDbContext(options);
        return db.Model;
    }

    private static StockReservation CreateActive(int qty = 5) =>
        StockReservation.Create(
            batchId: Guid.NewGuid(),
            referenceType: "WholesaleDraft",
            referenceId: "ORD-0001",
            quantity: qty,
            expiresAtUtc: NowUtc.AddHours(2),
            createdAtUtc: NowUtc,
            locationId: Guid.NewGuid());

    [Fact]
    public void Create_RejectsNonPositiveQuantityAndInvalidExpiryWindow()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CreateActive(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => CreateActive(-3));
        Assert.Throws<ArgumentException>(() => StockReservation.Create(
            Guid.NewGuid(), "RetailDraft", "DRF-1", 2, NowUtc, NowUtc));
    }

    [Fact]
    public void StateTransitions_AllowActiveToTerminalOnce_AndRejectSubsequentTransitions()
    {
        var released = CreateActive();
        released.Release();
        Assert.Equal(StockReservationStatus.Released, released.Status);
        Assert.Throws<InvalidOperationException>(released.Consume);
        Assert.Throws<InvalidOperationException>(() => released.MarkExpired(NowUtc.AddDays(1)));

        var consumed = CreateActive();
        consumed.Consume();
        Assert.Equal(StockReservationStatus.Consumed, consumed.Status);
        Assert.Throws<InvalidOperationException>(consumed.Release);

        var expired = CreateActive();
        Assert.Throws<InvalidOperationException>(() => expired.MarkExpired(NowUtc.AddMinutes(30)));
        expired.MarkExpired(NowUtc.AddHours(2));
        Assert.Equal(StockReservationStatus.Expired, expired.Status);
        Assert.Throws<InvalidOperationException>(expired.Release);
    }

    [Fact]
    public void OperationsDbContext_MapsStockReservationTableForeignKeysAndIndexes()
    {
        var model = BuildOperationsModel();
        var entity = model.FindEntityType(typeof(StockReservation));

        Assert.NotNull(entity);
        Assert.Equal("stock_reservations", entity!.GetTableName());
        Assert.Equal("operations", entity.GetSchema());

        var statusProp = entity.FindProperty(nameof(StockReservation.Status))!;
        Assert.Equal("character varying(24)", statusProp.GetColumnType());
        Assert.Equal(typeof(string), statusProp.GetProviderClrType());
        Assert.Equal((StockReservationStatus)(-1), statusProp.Sentinel);

        var rowVersion = entity.FindProperty(nameof(StockReservation.RowVersion))!;
        Assert.Equal("xmin", rowVersion.GetColumnName());
        Assert.Equal("xid", rowVersion.GetColumnType());
        Assert.True(rowVersion.IsConcurrencyToken);

        var batchFk = entity.GetForeignKeys()
            .FirstOrDefault(fk => fk.Properties.Count == 1 && fk.Properties[0].Name == nameof(StockReservation.BatchId));
        Assert.NotNull(batchFk);
        Assert.Equal(typeof(Batch), batchFk!.PrincipalEntityType.ClrType);
        Assert.Equal(DeleteBehavior.Restrict, batchFk.DeleteBehavior);

        var locationFk = entity.GetForeignKeys()
            .FirstOrDefault(fk => fk.Properties.Count == 1 && fk.Properties[0].Name == nameof(StockReservation.LocationId));
        Assert.NotNull(locationFk);
        Assert.Equal(typeof(InventoryLocation), locationFk!.PrincipalEntityType.ClrType);
        Assert.Equal(DeleteBehavior.Restrict, locationFk.DeleteBehavior);

        Assert.Contains(entity.GetIndexes(), i => i.Properties.Select(p => p.Name)
            .SequenceEqual([nameof(StockReservation.BatchId), nameof(StockReservation.Status)]));
        Assert.Contains(entity.GetIndexes(), i => i.Properties.Select(p => p.Name)
            .SequenceEqual([nameof(StockReservation.ReferenceType), nameof(StockReservation.ReferenceId)]));
        Assert.Contains(entity.GetIndexes(), i => i.Properties.Select(p => p.Name)
            .SequenceEqual([nameof(StockReservation.Status), nameof(StockReservation.ExpiresAtUtc)]));
    }
}
