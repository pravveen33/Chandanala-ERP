using System.Security.Cryptography;
using System.Text;
using ChandanalaCore.Inventory;

namespace Chandanala.ERP.Application.Inventory.Services;

public enum ExpiryRiskBucket
{
    Expired = 0,
    Days0To30 = 1,
    Days31To60 = 2,
    Days61To90 = 3,
    Safe = 4
}

public sealed record NearExpiryBatchInput(
    Guid ProductId,
    string ProductName,
    string BatchNumber,
    DateOnly ExpiryDate,
    Guid SupplierId,
    int TabletsPerStrip,
    int FullStrips,
    int LooseTablets,
    decimal CostPerStrip);

public sealed record NearExpiryBatchSnapshot(
    Guid ProductId,
    string ProductName,
    string BatchNumber,
    DateOnly ExpiryDate,
    Guid SupplierId,
    int FullStrips,
    int LooseTablets,
    int TotalTablets,
    decimal EstimatedCostValue,
    ExpiryRiskBucket Bucket,
    int DaysRemaining);

public sealed record DraftPurchaseReturnProposal(
    Guid ProposalId,
    Guid SupplierId,
    ExpiryRiskBucket Bucket,
    IReadOnlyList<NearExpiryBatchSnapshot> LineItems,
    decimal TotalEstimatedCredit,
    DateTimeOffset CreatedAtUtc,
    bool RequiresManualApproval = true);

public sealed record NearExpiryReturnDraftReport(
    DateOnly AsOfUtcDate,
    DateTimeOffset GeneratedAtUtc,
    IReadOnlyList<NearExpiryBatchSnapshot> Snapshots,
    IReadOnlyList<DraftPurchaseReturnProposal> ReturnProposals,
    IReadOnlyList<NearExpiryBatchSnapshot> QuarantineWriteOff);

public interface INearExpiryReturnDraftService
{
    ExpiryRiskBucket ClassifyBucket(DateOnly expiryDate, DateOnly asOfUtcDate);

    NearExpiryReturnDraftReport GenerateReport(IEnumerable<NearExpiryBatchInput> batches);
}

/// <summary>
/// Pure, deterministic 90/60/30-day near-expiry batch reporter and draft purchase return proposal generator.
/// Never auto-posts returns, never mutates live inventory or GL tables, and uses zero AI/LLM logic.
/// </summary>
public sealed class NearExpiryReturnDraftService : INearExpiryReturnDraftService
{
    private readonly TimeProvider _timeProvider;

    public NearExpiryReturnDraftService(TimeProvider? timeProvider = null)
    {
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public ExpiryRiskBucket ClassifyBucket(DateOnly expiryDate, DateOnly asOfUtcDate)
    {
        var daysRemaining = expiryDate.DayNumber - asOfUtcDate.DayNumber;
        return daysRemaining switch
        {
            <= 0 => ExpiryRiskBucket.Expired,
            <= 30 => ExpiryRiskBucket.Days0To30,
            <= 60 => ExpiryRiskBucket.Days31To60,
            <= 90 => ExpiryRiskBucket.Days61To90,
            _ => ExpiryRiskBucket.Safe
        };
    }

    public NearExpiryReturnDraftReport GenerateReport(IEnumerable<NearExpiryBatchInput> batches)
    {
        ArgumentNullException.ThrowIfNull(batches);

        var nowUtc = _timeProvider.GetUtcNow().ToUniversalTime();
        var asOfUtcDate = DateOnly.FromDateTime(nowUtc.UtcDateTime);

        var snapshots = new List<NearExpiryBatchSnapshot>();

        foreach (var item in batches)
        {
            ArgumentNullException.ThrowIfNull(item);

            if (item.TabletsPerStrip <= 0)
                throw new ArgumentOutOfRangeException(nameof(batches), item.TabletsPerStrip, "TabletsPerStrip must be greater than zero.");

            if (item.CostPerStrip < 0m)
                throw new ArgumentOutOfRangeException(nameof(batches), item.CostPerStrip, "CostPerStrip cannot be negative.");

            var totalTablets = StripStockMath.ToTablets(item.FullStrips, item.LooseTablets, item.TabletsPerStrip);
            if (totalTablets == 0)
                continue;

            var (normalizedStrips, normalizedLoose) = StripStockMath.SplitTablets(totalTablets, item.TabletsPerStrip);
            var perTabletCost = item.CostPerStrip / item.TabletsPerStrip;
            var estimatedCost = Math.Round(perTabletCost * totalTablets, 2, MidpointRounding.AwayFromZero);
            var daysRemaining = item.ExpiryDate.DayNumber - asOfUtcDate.DayNumber;
            var bucket = ClassifyBucket(item.ExpiryDate, asOfUtcDate);

            snapshots.Add(new NearExpiryBatchSnapshot(
                ProductId: item.ProductId,
                ProductName: item.ProductName.Trim(),
                BatchNumber: item.BatchNumber.Trim(),
                ExpiryDate: item.ExpiryDate,
                SupplierId: item.SupplierId,
                FullStrips: normalizedStrips,
                LooseTablets: normalizedLoose,
                TotalTablets: totalTablets,
                EstimatedCostValue: estimatedCost,
                Bucket: bucket,
                DaysRemaining: daysRemaining));
        }

        var orderedSnapshots = snapshots
            .OrderBy(s => s.ExpiryDate)
            .ThenBy(s => s.SupplierId)
            .ThenBy(s => s.ProductName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(s => s.BatchNumber, StringComparer.OrdinalIgnoreCase)
            .ThenBy(s => s.ProductId)
            .ToList();

        var quarantine = orderedSnapshots
            .Where(s => s.Bucket == ExpiryRiskBucket.Expired)
            .ToList();

        var proposals = orderedSnapshots
            .Where(s => s.Bucket is ExpiryRiskBucket.Days0To30 or ExpiryRiskBucket.Days31To60 or ExpiryRiskBucket.Days61To90)
            .GroupBy(s => (s.SupplierId, s.Bucket))
            .OrderBy(g => g.Key.SupplierId)
            .ThenBy(g => g.Key.Bucket)
            .Select(g =>
            {
                var lineItems = g
                    .OrderBy(s => s.ExpiryDate)
                    .ThenBy(s => s.ProductId)
                    .ThenBy(s => s.BatchNumber, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                var totalCredit = Math.Round(lineItems.Sum(l => l.EstimatedCostValue), 2, MidpointRounding.AwayFromZero);
                var proposalId = CreateDeterministicProposalId(asOfUtcDate, g.Key.SupplierId, g.Key.Bucket, lineItems);

                return new DraftPurchaseReturnProposal(
                    ProposalId: proposalId,
                    SupplierId: g.Key.SupplierId,
                    Bucket: g.Key.Bucket,
                    LineItems: lineItems,
                    TotalEstimatedCredit: totalCredit,
                    CreatedAtUtc: nowUtc,
                    RequiresManualApproval: true);
            })
            .ToList();

        return new NearExpiryReturnDraftReport(
            AsOfUtcDate: asOfUtcDate,
            GeneratedAtUtc: nowUtc,
            Snapshots: orderedSnapshots,
            ReturnProposals: proposals,
            QuarantineWriteOff: quarantine);
    }

    private static Guid CreateDeterministicProposalId(
        DateOnly asOfUtcDate,
        Guid supplierId,
        ExpiryRiskBucket bucket,
        IReadOnlyList<NearExpiryBatchSnapshot> lineItems)
    {
        var sb = new StringBuilder();
        sb.Append("NEAR-EXPIRY-RETURN|");
        sb.Append(asOfUtcDate.ToString("yyyy-MM-dd"));
        sb.Append('|');
        sb.Append(supplierId.ToString("N"));
        sb.Append('|');
        sb.Append((int)bucket);

        foreach (var line in lineItems)
        {
            sb.Append('|');
            sb.Append(line.ProductId.ToString("N"));
            sb.Append(':');
            sb.Append(line.BatchNumber.ToUpperInvariant());
            sb.Append(':');
            sb.Append(line.ExpiryDate.ToString("yyyy-MM-dd"));
            sb.Append(':');
            sb.Append(line.TotalTablets);
            sb.Append(':');
            sb.Append(line.EstimatedCostValue.ToString("F2"));
        }

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString()));
        return new Guid(hash.AsSpan(0, 16));
    }
}
