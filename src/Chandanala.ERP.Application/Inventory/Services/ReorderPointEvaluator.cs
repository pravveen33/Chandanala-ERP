namespace Chandanala.ERP.Application.Inventory.Services;

public sealed record ReorderEvaluation(
    int Threshold,
    int AvailableQuantity,
    bool NeedsReorder,
    bool IsOutOfStock,
    int ShortageQuantity,
    int SuggestedOrderQuantity);

public static class ReorderPointEvaluator
{
    public static int ResolveThreshold(int reorderLevel, int minimumStock)
        => reorderLevel > 0 ? reorderLevel : minimumStock;

    public static bool IsLowStock(int availableQuantity, int reorderLevel, int minimumStock)
    {
        var threshold = ResolveThreshold(reorderLevel, minimumStock);
        return threshold > 0 && availableQuantity > 0 && availableQuantity <= threshold;
    }

    public static ReorderEvaluation Evaluate(
        int availableQuantity,
        int reorderLevel,
        int minimumStock,
        int maximumStock)
    {
        var safeAvailable = Math.Max(0, availableQuantity);
        var threshold = ResolveThreshold(reorderLevel, minimumStock);
        var isOutOfStock = safeAvailable == 0;

        if (threshold <= 0 || safeAvailable > threshold)
        {
            return new ReorderEvaluation(
                Threshold: threshold,
                AvailableQuantity: safeAvailable,
                NeedsReorder: false,
                IsOutOfStock: isOutOfStock,
                ShortageQuantity: 0,
                SuggestedOrderQuantity: 0);
        }

        var shortage = Math.Max(0, threshold - safeAvailable);
        var suggested = maximumStock > safeAvailable
            ? maximumStock - safeAvailable
            : shortage;

        return new ReorderEvaluation(
            Threshold: threshold,
            AvailableQuantity: safeAvailable,
            NeedsReorder: true,
            IsOutOfStock: isOutOfStock,
            ShortageQuantity: shortage,
            SuggestedOrderQuantity: suggested);
    }
}
