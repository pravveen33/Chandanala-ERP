using Chandanala.ERP.Domain.Operations.Entities;

namespace Chandanala.ERP.Application.Inventory.Services;

public sealed record ExpiryBucketSummary(
    int ExpiredCount,
    int Days0To30Count,
    int Days31To60Count,
    int Days61To90Count,
    int UnassignedLocationCount)
{
    public int TotalCount => ExpiredCount + Days0To30Count + Days31To60Count + Days61To90Count;
}

/// <summary>
/// Pure helper computing expiry risk buckets across active positive-stock batches,
/// including legacy promoted batches with <c>LocationId == null</c>.
/// </summary>
public static class ExpiryBucketCalculator
{
    public static ExpiryBucketSummary Summarize(
        IEnumerable<Batch> batches,
        DateOnly asOfDate,
        int nearExpiryDays = FefoBatchSelector.DefaultNearExpiryDays)
    {
        ArgumentNullException.ThrowIfNull(batches);

        var horizon = asOfDate.AddDays(nearExpiryDays);
        int expired = 0, d0To30 = 0, d31To60 = 0, d61To90 = 0, unassigned = 0;

        foreach (var batch in batches)
        {
            if (!batch.IsActive || batch.QuantityAvailable <= 0 || batch.ExpiryDate > horizon)
                continue;

            var daysLeft = batch.ExpiryDate.DayNumber - asOfDate.DayNumber;
            if (daysLeft < 0) expired++;
            else if (daysLeft <= 30) d0To30++;
            else if (daysLeft <= 60) d31To60++;
            else d61To90++;

            if (batch.LocationId is null)
                unassigned++;
        }

        return new ExpiryBucketSummary(expired, d0To30, d31To60, d61To90, unassigned);
    }
}
