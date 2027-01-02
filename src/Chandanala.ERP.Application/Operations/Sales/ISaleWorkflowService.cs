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
    Guid? VerifiedByPharmacistId = null);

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
