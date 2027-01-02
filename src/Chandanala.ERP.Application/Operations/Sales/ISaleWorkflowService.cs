using Chandanala.ERP.Domain.Compliance.Enums;
using Chandanala.ERP.Domain.Customers.Entities;
using Chandanala.ERP.Domain.Operations.Services;

namespace Chandanala.ERP.Application.Operations.Sales;

public sealed record CompleteSaleLineCommand(
    Guid MedicineId,
    string MedicineName,
    Guid BatchId,
    string BatchNo,
    int Quantity,
    int BaseUnits,
    int UnitsPerStrip,
    bool IsLooseUnit,
    decimal Rate,
    decimal Mrp,
    decimal DiscountAmount,
    decimal GstPercent,
    decimal NetAmount,
    bool IsGstInclusive = false,
    RegulatoryScheduleType ScheduleType = RegulatoryScheduleType.None,
    ControlledSubstanceType ControlledSubstanceType = ControlledSubstanceType.None,
    Guid? PrescriptionId = null,
    string? PrescriptionNumber = null,
    string? PatientName = null,
    string? PrescriberName = null,
    string? PrescriberRegistrationNumber = null,
    string? DuplicateCopyReference = null);

public sealed record SalePaymentLegCommand(
    string TenderMode,
    decimal Amount,
    decimal? TenderedAmount = null,
    string? ReferenceNo = null);

public sealed record NormalizedSalePaymentLeg(
    string TenderMode,
    decimal Amount,
    decimal? TenderedAmount,
    decimal ChangeReturned,
    string? ReferenceNo);

public sealed record CompleteSaleCommand(
    string IdempotencyKey,
    string PaymentMode,
    string CustomerName,
    string? CustomerMobile,
    string? DoctorName,
    string? PrescriptionReference,
    decimal Subtotal,
    decimal DiscountAmount,
    decimal GstAmount,
    decimal RoundOff,
    decimal GrandTotal,
    IReadOnlyList<CompleteSaleLineCommand> Lines,
    Guid ActorUserId,
    string ActorUserName,
    string ActorRole,
    Guid? VerifiedByPharmacistId = null,
    Guid? CustomerId = null,
    IReadOnlyList<SalePaymentLegCommand>? Payments = null);

public sealed record VerifiedSaleLineTotals(
    decimal GrossAmount,
    decimal DiscountAmount,
    decimal DiscountPercentage,
    decimal TaxableAmount,
    decimal GstAmount,
    decimal NetAmount);

public sealed record VerifiedSaleTotals(
    decimal Subtotal,
    decimal DiscountAmount,
    decimal GstAmount,
    decimal RoundOff,
    decimal GrandTotal,
    IReadOnlyList<VerifiedSaleLineTotals> Lines);

public sealed record CompleteSaleResult(
    bool IsDuplicate,
    Guid SaleId,
    string InvoiceNumber,
    Guid? JournalEntryId,
    string? ComplianceWarning,
    string? GlWarning);

public sealed record CancelSaleCommand(
    Guid SaleId,
    Guid ActorUserId,
    string ActorUserName,
    string ActorRole);

public sealed record CancelSaleResult(
    bool Cancelled,
    bool AlreadyCancelled,
    string InvoiceNumber);

public interface ISaleWorkflowService
{
    Task<IReadOnlyList<Guid>> GetRetailSellableLocationIdsAsync(CancellationToken ct = default);

    Task<IReadOnlyList<Customer>> GetActiveWholesaleCustomersAsync(CancellationToken ct = default);

    Task<CompleteSaleResult> CompleteSaleAsync(CompleteSaleCommand command, CancellationToken ct = default);

    Task<CancelSaleResult> CancelSaleAsync(CancelSaleCommand command, CancellationToken ct = default);
}

/// <summary>
/// Recomputes and validates sale line and header totals server-side using deterministic decimal math.
/// Rejects out-of-tolerance client-submitted totals instead of persisting unverified values.
/// </summary>
public static class SaleMathVerifier
{
    public const decimal RoundingTolerance = 0.01m;

    public static VerifiedSaleTotals RecomputeAndValidate(CompleteSaleCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (command.Lines is null || command.Lines.Count == 0)
        {
            throw new InvalidOperationException("At least one sale line item is required.");
        }

        var verifiedLines = new List<VerifiedSaleLineTotals>(command.Lines.Count);
        decimal subtotal = 0m;
        decimal discountTotal = 0m;
        decimal gstTotal = 0m;
        decimal linesNetTotal = 0m;

        foreach (var line in command.Lines)
        {
            if (line.Quantity <= 0)
            {
                throw new InvalidOperationException($"Line quantity must be greater than zero for '{line.MedicineName}'.");
            }

            if (line.Rate < 0m)
            {
                throw new InvalidOperationException($"Line rate cannot be negative for '{line.MedicineName}'.");
            }

            var gross = line.Quantity * line.Rate;
            if (line.DiscountAmount < 0m || line.DiscountAmount > gross)
            {
                throw new InvalidOperationException($"Invalid discount amount for '{line.MedicineName}'.");
            }

            var discountPercentage = gross > 0m
                ? Math.Round((line.DiscountAmount / gross) * 100m, 2, MidpointRounding.AwayFromZero)
                : 0m;

            var amountAfterDiscount = gross - line.DiscountAmount;
            var breakdown = line.IsGstInclusive
                ? RetailPricingCalculator.ExtractInclusiveGst(amountAfterDiscount, line.GstPercent)
                : RetailPricingCalculator.CalculateExclusiveGst(amountAfterDiscount, line.GstPercent);

            if (Math.Abs(breakdown.TotalAmount - line.NetAmount) > RoundingTolerance)
            {
                throw new InvalidOperationException(
                    $"Line total mismatch for '{line.MedicineName}': expected {breakdown.TotalAmount:N2}, received {line.NetAmount:N2}.");
            }

            subtotal += breakdown.TaxableAmount;
            discountTotal += line.DiscountAmount;
            gstTotal += breakdown.GstAmount;
            linesNetTotal += breakdown.TotalAmount;

            verifiedLines.Add(new VerifiedSaleLineTotals(
                GrossAmount: gross,
                DiscountAmount: line.DiscountAmount,
                DiscountPercentage: discountPercentage,
                TaxableAmount: breakdown.TaxableAmount,
                GstAmount: breakdown.GstAmount,
                NetAmount: breakdown.TotalAmount));
        }

        subtotal = Math.Round(subtotal, 2, MidpointRounding.AwayFromZero);
        discountTotal = Math.Round(discountTotal, 2, MidpointRounding.AwayFromZero);
        gstTotal = Math.Round(gstTotal, 2, MidpointRounding.AwayFromZero);
        var roundOff = Math.Round(command.RoundOff, 2, MidpointRounding.AwayFromZero);
        var grandTotal = Math.Round(linesNetTotal + roundOff, 2, MidpointRounding.AwayFromZero);

        if (Math.Abs(subtotal - command.Subtotal) > RoundingTolerance)
        {
            throw new InvalidOperationException(
                $"Subtotal mismatch: expected {subtotal:N2}, received {command.Subtotal:N2}.");
        }

        if (Math.Abs(discountTotal - command.DiscountAmount) > RoundingTolerance)
        {
            throw new InvalidOperationException(
                $"Discount mismatch: expected {discountTotal:N2}, received {command.DiscountAmount:N2}.");
        }

        if (Math.Abs(gstTotal - command.GstAmount) > RoundingTolerance)
        {
            throw new InvalidOperationException(
                $"GST total mismatch: expected {gstTotal:N2}, received {command.GstAmount:N2}.");
        }

        if (Math.Abs(grandTotal - command.GrandTotal) > RoundingTolerance)
        {
            throw new InvalidOperationException(
                $"GrandTotal mismatch: expected {grandTotal:N2}, received {command.GrandTotal:N2}.");
        }

        return new VerifiedSaleTotals(
            Subtotal: subtotal,
            DiscountAmount: discountTotal,
            GstAmount: gstTotal,
            RoundOff: roundOff,
            GrandTotal: grandTotal,
            Lines: verifiedLines);
    }
}

/// <summary>
/// Deterministic validator for split tender legs on retail/wholesale sales.
/// Enforces positive amounts, allowed tender modes, UPI UTR presence, Cash-only change,
/// CustomerId requirement for Credit legs, and exact sum equality to GrandTotal.
/// </summary>
public static class SplitPaymentValidator
{
    public const string Cash = "CASH";
    public const string Upi = "UPI";
    public const string Card = "CARD";
    public const string Credit = "CREDIT";

    private static readonly HashSet<string> AllowedModes = new(StringComparer.OrdinalIgnoreCase)
    {
        Cash,
        Upi,
        Card,
        Credit
    };

    public static IReadOnlyList<NormalizedSalePaymentLeg> ValidateAndNormalize(
        IReadOnlyList<SalePaymentLegCommand> legs,
        decimal grandTotal,
        Guid? customerId)
    {
        ArgumentNullException.ThrowIfNull(legs);

        if (legs.Count == 0)
        {
            throw new InvalidOperationException("At least one payment leg is required.");
        }

        var expectedTotal = Math.Round(grandTotal, 2, MidpointRounding.AwayFromZero);
        if (expectedTotal <= 0m)
        {
            throw new InvalidOperationException("GrandTotal must be greater than zero for split payments.");
        }

        var normalized = new List<NormalizedSalePaymentLeg>(legs.Count);
        decimal sum = 0m;

        for (var i = 0; i < legs.Count; i++)
        {
            var leg = legs[i];
            if (leg is null)
            {
                throw new InvalidOperationException($"Payment leg at index {i} cannot be null.");
            }

            if (string.IsNullOrWhiteSpace(leg.TenderMode))
            {
                throw new InvalidOperationException($"Payment leg {i + 1} is missing TenderMode.");
            }

            var mode = leg.TenderMode.Trim().ToUpperInvariant();
            if (!AllowedModes.Contains(mode))
            {
                throw new InvalidOperationException(
                    $"Unsupported tender mode '{leg.TenderMode}' on leg {i + 1}. Allowed: CASH, UPI, CARD, CREDIT.");
            }

            var amount = Math.Round(leg.Amount, 2, MidpointRounding.AwayFromZero);
            if (amount <= 0m)
            {
                throw new InvalidOperationException(
                    $"Tender amount must be greater than zero on {mode} leg {i + 1}.");
            }

            decimal? tendered = leg.TenderedAmount.HasValue
                ? Math.Round(leg.TenderedAmount.Value, 2, MidpointRounding.AwayFromZero)
                : null;

            decimal changeReturned;
            if (mode == Cash)
            {
                if (tendered.HasValue && tendered.Value < amount)
                {
                    throw new InvalidOperationException(
                        $"CASH tendered amount ({tendered.Value:N2}) cannot be less than tender amount ({amount:N2}).");
                }

                changeReturned = tendered.HasValue ? tendered.Value - amount : 0m;
            }
            else
            {
                if (tendered.HasValue && tendered.Value != amount)
                {
                    throw new InvalidOperationException(
                        $"Non-cash tender mode '{mode}' cannot have tendered amount ({tendered.Value:N2}) different from amount ({amount:N2}).");
                }

                changeReturned = 0m;
            }

            var referenceNo = string.IsNullOrWhiteSpace(leg.ReferenceNo) ? null : leg.ReferenceNo.Trim();
            if (mode == Upi && referenceNo is null)
            {
                throw new InvalidOperationException("UPI tender leg requires a non-blank UTR/reference number.");
            }

            if (referenceNo is not null && referenceNo.Length > 100)
            {
                throw new InvalidOperationException($"Reference number on {mode} leg {i + 1} cannot exceed 100 characters.");
            }

            if (mode == Credit && (!customerId.HasValue || customerId.Value == Guid.Empty))
            {
                throw new InvalidOperationException("CREDIT tender leg requires a valid CustomerId.");
            }

            sum += amount;
            normalized.Add(new NormalizedSalePaymentLeg(
                TenderMode: mode,
                Amount: amount,
                TenderedAmount: tendered,
                ChangeReturned: changeReturned,
                ReferenceNo: referenceNo));
        }

        sum = Math.Round(sum, 2, MidpointRounding.AwayFromZero);
        if (sum != expectedTotal)
        {
            throw new InvalidOperationException(
                $"Split payment total ({sum:N2}) must equal GrandTotal ({expectedTotal:N2}).");
        }

        return normalized;
    }
}
