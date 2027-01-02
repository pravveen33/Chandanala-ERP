namespace Chandanala.ERP.Domain.Operations.Entities;

/// <summary>
/// Immutable append-only tender leg belonging to an <c>operations.sales</c> invoice.
/// </summary>
public sealed class SalePayment
{
    public const string Cash = "CASH";
    public const string Upi = "UPI";
    public const string Card = "CARD";
    public const string Credit = "CREDIT";

    public static readonly IReadOnlySet<string> AllowedModes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        Cash,
        Upi,
        Card,
        Credit
    };

    private SalePayment()
    {
    }

    public Guid Id { get; private set; }

    public Guid SaleId { get; private set; }

    public string TenderMode { get; private set; } = string.Empty;

    public decimal Amount { get; private set; }

    public decimal? TenderedAmount { get; private set; }

    public decimal ChangeReturned { get; private set; }

    public string? ReferenceNo { get; private set; }

    public DateTimeOffset CreatedUtc { get; private set; }

    public static SalePayment Create(
        Guid saleId,
        string tenderMode,
        decimal amount,
        decimal? tenderedAmount = null,
        string? referenceNo = null,
        DateTimeOffset? createdUtc = null)
    {
        if (saleId == Guid.Empty)
        {
            throw new ArgumentException("SaleId is required.", nameof(saleId));
        }

        if (string.IsNullOrWhiteSpace(tenderMode))
        {
            throw new ArgumentException("TenderMode is required.", nameof(tenderMode));
        }

        var normalizedMode = tenderMode.Trim().ToUpperInvariant();
        if (!AllowedModes.Contains(normalizedMode))
        {
            throw new ArgumentException($"Unsupported tender mode '{tenderMode}'. Allowed: CASH, UPI, CARD, CREDIT.", nameof(tenderMode));
        }

        var roundedAmount = Math.Round(amount, 2, MidpointRounding.AwayFromZero);
        if (roundedAmount <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), amount, "Tender amount must be greater than zero.");
        }

        decimal? roundedTendered = tenderedAmount.HasValue
            ? Math.Round(tenderedAmount.Value, 2, MidpointRounding.AwayFromZero)
            : null;

        if (roundedTendered.HasValue && roundedTendered.Value < roundedAmount)
        {
            throw new ArgumentOutOfRangeException(nameof(tenderedAmount), tenderedAmount, "Tendered amount cannot be less than tender amount.");
        }

        decimal changeReturned;
        if (normalizedMode == Cash)
        {
            changeReturned = roundedTendered.HasValue ? roundedTendered.Value - roundedAmount : 0m;
        }
        else
        {
            if (roundedTendered.HasValue && roundedTendered.Value != roundedAmount)
            {
                throw new ArgumentException($"Non-cash tender mode '{normalizedMode}' cannot have tendered amount different from amount.", nameof(tenderedAmount));
            }

            changeReturned = 0m;
        }

        var normalizedRef = string.IsNullOrWhiteSpace(referenceNo) ? null : referenceNo.Trim();
        if (normalizedMode == Upi && normalizedRef is null)
        {
            throw new ArgumentException("UPI tender leg requires a non-blank UTR/reference number.", nameof(referenceNo));
        }

        if (normalizedRef is not null && normalizedRef.Length > 100)
        {
            throw new ArgumentException("Reference number cannot exceed 100 characters.", nameof(referenceNo));
        }

        return new SalePayment
        {
            Id = Guid.NewGuid(),
            SaleId = saleId,
            TenderMode = normalizedMode,
            Amount = roundedAmount,
            TenderedAmount = roundedTendered,
            ChangeReturned = changeReturned,
            ReferenceNo = normalizedRef,
            CreatedUtc = createdUtc ?? DateTimeOffset.UtcNow
        };
    }
}
