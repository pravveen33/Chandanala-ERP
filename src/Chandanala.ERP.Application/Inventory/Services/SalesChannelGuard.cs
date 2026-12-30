using Chandanala.ERP.Domain.Medicines.Entities;
using Chandanala.ERP.Domain.Operations.Entities;

namespace Chandanala.ERP.Application.Inventory.Services;

/// <summary>
/// Deterministic channel guard connecting <see cref="Medicine"/> channel toggles
/// (<c>AllowRetailSale</c> / <c>AllowDistributionSale</c>) and <see cref="FefoBatchSelector"/>
/// retail location isolation (<c>IsRetailSellable</c>).
/// </summary>
public static class SalesChannelGuard
{
    public static IReadOnlyList<Medicine> FilterMedicinesForChannel(
        IEnumerable<Medicine> medicines,
        bool isRetail)
    {
        ArgumentNullException.ThrowIfNull(medicines);

        return medicines
            .Where(m => m.IsAllowedForChannel(isRetail))
            .ToList();
    }

    public static void EnsureMedicineAllowedForChannel(Medicine medicine, bool isRetail)
    {
        ArgumentNullException.ThrowIfNull(medicine);

        if (!medicine.IsAllowedForChannel(isRetail))
        {
            var channelLabel = isRetail ? "retail" : "distribution/wholesale";
            throw new InvalidOperationException(
                $"Medicine '{medicine.BrandName}' is not enabled for {channelLabel} sales.");
        }
    }

    public static IReadOnlyList<Batch> SelectBatchesForChannel(
        IEnumerable<Batch> batches,
        DateOnly asOfDate,
        bool isRetail,
        IReadOnlySet<Guid> retailSellableLocationIds,
        bool includeUnassignedLegacyBatches = true)
    {
        ArgumentNullException.ThrowIfNull(batches);
        ArgumentNullException.ThrowIfNull(retailSellableLocationIds);

        return isRetail
            ? FefoBatchSelector.SelectRetailSellableBatches(
                batches,
                asOfDate,
                retailSellableLocationIds,
                includeUnassignedLegacyBatches)
            : FefoBatchSelector.SelectSellableBatches(batches, asOfDate);
    }

    public static FefoAllocationResult AllocateBatchesForChannel(
        IEnumerable<Batch> batches,
        int requestedQuantity,
        DateOnly asOfDate,
        bool isRetail,
        IReadOnlySet<Guid> retailSellableLocationIds,
        bool includeUnassignedLegacyBatches = true)
    {
        ArgumentNullException.ThrowIfNull(batches);
        ArgumentNullException.ThrowIfNull(retailSellableLocationIds);

        return isRetail
            ? FefoBatchSelector.AllocateRetailFefo(
                batches,
                requestedQuantity,
                asOfDate,
                retailSellableLocationIds,
                includeUnassignedLegacyBatches)
            : FefoBatchSelector.AllocateFefo(batches, requestedQuantity, asOfDate);
    }
}
