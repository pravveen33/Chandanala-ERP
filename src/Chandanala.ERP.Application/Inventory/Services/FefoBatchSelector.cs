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

    /// <summary>
    /// Selects sellable batches eligible for retail counter billing in strict FEFO order,
    /// strictly excluding any batch assigned to a non-retail location (e.g. distribution godown).
    /// </summary>
    public static IReadOnlyList<Batch> SelectRetailSellableBatches(
        IEnumerable<Batch> batches,
        DateOnly asOfDate,
        IReadOnlySet<Guid> retailSellableLocationIds,
        bool includeUnassignedLegacyBatches = true)
    {
        ArgumentNullException.ThrowIfNull(batches);
        ArgumentNullException.ThrowIfNull(retailSellableLocationIds);

        return SelectSellableBatches(batches, asOfDate)
            .Where(b => IsRetailLocationEligible(b, retailSellableLocationIds, includeUnassignedLegacyBatches))
            .ToList();
    }

    /// <summary>
    /// Transition rule: batches with <c>LocationId == null</c> (created before PR 2 introduced
    /// <c>InventoryLocation</c> with zero destructive backfill) remain eligible by default so
    /// legacy store stock is not blocked. Any batch assigned to a non-null location that is not
    /// in <paramref name="retailSellableLocationIds"/> (e.g. GODOWN-MAIN) is strictly excluded.
    /// </summary>
    public static bool IsRetailLocationEligible(
        Batch batch,
        IReadOnlySet<Guid> retailSellableLocationIds,
        bool includeUnassignedLegacyBatches = true)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(retailSellableLocationIds);

        if (batch.LocationId is null)
            return includeUnassignedLegacyBatches;

        return retailSellableLocationIds.Contains(batch.LocationId.Value);
    }

    public static FefoAllocationResult AllocateFefo(
        IEnumerable<Batch> batches,
        int requestedQuantity,
        DateOnly asOfDate)
    {
        ArgumentNullException.ThrowIfNull(batches);

        return AllocateFromOrderedBatches(SelectSellableBatches(batches, asOfDate), requestedQuantity);
    }

    public static FefoAllocationResult AllocateRetailFefo(
        IEnumerable<Batch> batches,
        int requestedQuantity,
        DateOnly asOfDate,
        IReadOnlySet<Guid> retailSellableLocationIds,
        bool includeUnassignedLegacyBatches = true)
    {
        ArgumentNullException.ThrowIfNull(batches);
        ArgumentNullException.ThrowIfNull(retailSellableLocationIds);

        return AllocateFromOrderedBatches(
            SelectRetailSellableBatches(batches, asOfDate, retailSellableLocationIds, includeUnassignedLegacyBatches),
            requestedQuantity);
    }

    private static FefoAllocationResult AllocateFromOrderedBatches(
        IReadOnlyList<Batch> orderedBatches,
        int requestedQuantity)
    {
        if (requestedQuantity <= 0)
            return new FefoAllocationResult([], 0, 0);

        var remaining = requestedQuantity;
        var allocations = new List<FefoBatchAllocation>();

        foreach (var batch in orderedBatches)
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
