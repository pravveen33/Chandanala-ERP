namespace ChandanalaCore.Inventory;

public sealed record ReturnAdjustmentRequest(
    Guid ProductId,
    string BatchNumber,
    DateOnly ExpiryDate,
    DateOnly ReturnDate,
    int TabletsPerStrip,
    decimal StripMrp,
    decimal SoldLineTotal,
    int SoldTotalTablets,
    int ReturnedStrips,
    int ReturnedLooseTablets,
    bool IsSealBroken,
    string ReferenceDocNo,
    DrugComplianceMeta InvoiceComplianceSnapshot,
    DateTimeOffset CreatedAtUtc);

public sealed record ReturnAdjustmentResult(
    int ReturnedTotalTablets,
    decimal RefundAmount,
    decimal EffectivePerTabletRate,
    bool IsQuarantined,
    string QuarantineReason,
    int RestockedSellableTablets,
    StockMovementType PrimaryMovementType,
    StockLedgerEntry? LedgerEntry,
    DrugComplianceMeta PreservedComplianceSnapshot);

public static class ReturnAdjustmentCalculator
{
    public static ReturnAdjustmentResult Calculate(ReturnAdjustmentRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.InvoiceComplianceSnapshot);

        if (request.TabletsPerStrip <= 0)
            throw new ArgumentOutOfRangeException(nameof(request.TabletsPerStrip), request.TabletsPerStrip, "Tablets per strip must be greater than zero.");

        if (request.SoldTotalTablets <= 0)
            throw new ArgumentOutOfRangeException(nameof(request.SoldTotalTablets), request.SoldTotalTablets, "SoldTotalTablets must be greater than zero.");

        if (request.SoldLineTotal < 0m)
            throw new ArgumentOutOfRangeException(nameof(request.SoldLineTotal), request.SoldLineTotal, "SoldLineTotal cannot be negative.");

        if (request.StripMrp < 0m)
            throw new ArgumentOutOfRangeException(nameof(request.StripMrp), request.StripMrp, "StripMrp cannot be negative.");

        var returnedTablets = StripStockMath.ToTablets(
            request.ReturnedStrips,
            request.ReturnedLooseTablets,
            request.TabletsPerStrip);

        if (returnedTablets <= 0)
            throw new ArgumentOutOfRangeException(nameof(request), "Returned quantity must be greater than zero tablets.");

        if (returnedTablets > request.SoldTotalTablets)
            throw new ArgumentOutOfRangeException(nameof(request), $"Returned tablets ({returnedTablets}) cannot exceed sold tablets ({request.SoldTotalTablets}).");

        // Prorate deterministically from the actual sold line total (never charging/refunding full strip MRP for loose tablets).
        var rawPerTabletRate = request.SoldLineTotal / request.SoldTotalTablets;
        var capPerTabletRate = request.StripMrp / request.TabletsPerStrip;
        var effectivePerTabletRate = Math.Min(rawPerTabletRate, capPerTabletRate);
        var refundAmount = Math.Round(effectivePerTabletRate * returnedTablets, 2, MidpointRounding.AwayFromZero);

        var immutableSnapshot = request.InvoiceComplianceSnapshot.Snapshot();

        var isExpired = request.ExpiryDate < request.ReturnDate;
        var isQuarantined = isExpired || request.IsSealBroken;

        if (isQuarantined)
        {
            var reason = isExpired && request.IsSealBroken
                ? "Expired and broken seal"
                : isExpired
                    ? "Expired batch"
                    : "Broken seal / damaged";

            // Route to ShortageWriteOff / quarantine — zero restock into sellable inventory.
            var writeOffEntry = StockLedgerEntry.Create(
                productId: request.ProductId,
                batchNumber: request.BatchNumber,
                expiryDate: request.ExpiryDate,
                tabletsPerStrip: request.TabletsPerStrip,
                deltaTablets: -returnedTablets,
                type: StockMovementType.ShortageWriteOff,
                referenceDocNo: request.ReferenceDocNo,
                createdAtUtc: request.CreatedAtUtc,
                complianceSnapshot: immutableSnapshot);

            return new ReturnAdjustmentResult(
                ReturnedTotalTablets: returnedTablets,
                RefundAmount: refundAmount,
                EffectivePerTabletRate: Math.Round(effectivePerTabletRate, 4, MidpointRounding.AwayFromZero),
                IsQuarantined: true,
                QuarantineReason: reason,
                RestockedSellableTablets: 0,
                PrimaryMovementType: StockMovementType.ShortageWriteOff,
                LedgerEntry: writeOffEntry,
                PreservedComplianceSnapshot: immutableSnapshot);
        }

        var movementType = request.ReturnedStrips > 0 && request.ReturnedLooseTablets == 0
            ? StockMovementType.ReturnStrip
            : StockMovementType.ReturnLooseTablet;

        var returnEntry = StockLedgerEntry.Create(
            productId: request.ProductId,
            batchNumber: request.BatchNumber,
            expiryDate: request.ExpiryDate,
            tabletsPerStrip: request.TabletsPerStrip,
            deltaTablets: returnedTablets,
            type: movementType,
            referenceDocNo: request.ReferenceDocNo,
            createdAtUtc: request.CreatedAtUtc,
            complianceSnapshot: immutableSnapshot);

        return new ReturnAdjustmentResult(
            ReturnedTotalTablets: returnedTablets,
            RefundAmount: refundAmount,
            EffectivePerTabletRate: Math.Round(effectivePerTabletRate, 4, MidpointRounding.AwayFromZero),
            IsQuarantined: false,
            QuarantineReason: string.Empty,
            RestockedSellableTablets: returnedTablets,
            PrimaryMovementType: movementType,
            LedgerEntry: returnEntry,
            PreservedComplianceSnapshot: immutableSnapshot);
    }
}
