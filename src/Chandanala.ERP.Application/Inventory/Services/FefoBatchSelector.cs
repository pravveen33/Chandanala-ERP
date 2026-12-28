using Chandanala.ERP.Domain.Operations.Entities;

namespace Chandanala.ERP.Application.Inventory.Services;

public sealed record FefoBatchAllocation(
    Guid BatchId,
    string BatchNumber,
    DateOnly ExpiryDate,
    int Quantity);

public sealed record FefoAllocationResult(
    IReadOnlyList<FefoBatchAllocation> Allocations,
    int TotalAllocated,
    int ShortageQuantity)
{
    public bool IsFullyAllocated => ShortageQuantity == 0;
}

public static class FefoBatchSelector
{
    public const int DefaultNearExpiryDays = 90;

    public static IReadOnlyList<Batch> OrderByFefo(IEnumerable<Batch> batches)
    {
        ArgumentNullException.ThrowIfNull(batches);

        return batches
            .OrderBy(b => b.ExpiryDate)
            .ThenBy(b => b.BatchNumber, StringComparer.OrdinalIgnoreCase)
            .ThenBy(b => b.Id)
            .ToList();
    }

    public static IReadOnlyList<Batch> SelectSellableBatches(IEnumerable<Batch> batches, DateOnly asOfDate)
    {
        ArgumentNullException.ThrowIfNull(batches);

        return batches
            .Where(b => b.IsActive && b.Status == BatchStatus.Active && b.EligibleQuantity > 0 && !IsExpired(b, asOfDate))
            .OrderBy(b => b.ExpiryDate)
            .ThenBy(b => b.BatchNumber, StringComparer.OrdinalIgnoreCase)
            .ThenBy(b => b.Id)
            .ToList();
    }

    public static FefoAllocationResult AllocateFefo(
        IEnumerable<Batch> batches,
        int requestedQuantity,
        DateOnly asOfDate)
    {
        ArgumentNullException.ThrowIfNull(batches);

        if (requestedQuantity <= 0)
            return new FefoAllocationResult([], 0, 0);

        var remaining = requestedQuantity;
        var allocations = new List<FefoBatchAllocation>();

        foreach (var batch in SelectSellableBatches(batches, asOfDate))
        {
            if (remaining <= 0)
                break;

            var take = Math.Min(batch.EligibleQuantity, remaining);
            allocations.Add(new FefoBatchAllocation(batch.Id, batch.BatchNumber, batch.ExpiryDate, take));
            remaining -= take;
        }

        return new FefoAllocationResult(
            allocations,
            requestedQuantity - remaining,
            remaining);
    }

    public static bool IsExpired(Batch batch, DateOnly asOfDate)
    {
        ArgumentNullException.ThrowIfNull(batch);
        return batch.ExpiryDate < asOfDate;
    }

    public static bool IsNearExpiry(Batch batch, DateOnly asOfDate, int nearExpiryDays = DefaultNearExpiryDays)
    {
        ArgumentNullException.ThrowIfNull(batch);
        return !IsExpired(batch, asOfDate) && batch.ExpiryDate <= asOfDate.AddDays(nearExpiryDays);
    }
}
