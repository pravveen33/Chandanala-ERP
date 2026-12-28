namespace ChandanalaCore.Inventory;

/// <summary>
/// Immutable append-only ledger entry recording stock movement in atomic tablets.
/// </summary>
public sealed class StockLedgerEntry
{
    private StockLedgerEntry()
    {
    }

    public Guid EntryId { get; private set; }

    public Guid ProductId { get; private set; }

    public string BatchNumber { get; private set; } = string.Empty;

    public DateOnly ExpiryDate { get; private set; }

    public int TabletsPerStrip { get; private set; }

    public int DeltaTablets { get; private set; }

    public StockMovementType Type { get; private set; }

    public string ReferenceDocNo { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DrugComplianceMeta? ComplianceSnapshot { get; private set; }

    // Mapped to PostgreSQL system column xmin in EF configuration
    public uint RowVersion { get; private set; }

    public static StockLedgerEntry Create(
        Guid productId,
        string batchNumber,
        DateOnly expiryDate,
        int tabletsPerStrip,
        int deltaTablets,
        StockMovementType type,
        string referenceDocNo,
        DateTimeOffset createdAtUtc,
        DrugComplianceMeta? complianceSnapshot = null,
        Guid? entryId = null)
    {
        if (productId == Guid.Empty)
            throw new ArgumentException("ProductId is required.", nameof(productId));

        if (string.IsNullOrWhiteSpace(batchNumber))
            throw new ArgumentException("BatchNumber is required.", nameof(batchNumber));

        if (tabletsPerStrip <= 0)
            throw new ArgumentOutOfRangeException(nameof(tabletsPerStrip), tabletsPerStrip, "Tablets per strip must be greater than zero.");

        if (deltaTablets == 0)
            throw new ArgumentOutOfRangeException(nameof(deltaTablets), deltaTablets, "DeltaTablets cannot be zero.");

        if (!Enum.IsDefined(type))
            throw new ArgumentOutOfRangeException(nameof(type), type, "Unsupported stock movement type.");

        if (string.IsNullOrWhiteSpace(referenceDocNo))
            throw new ArgumentException("ReferenceDocNo is required.", nameof(referenceDocNo));

        return new StockLedgerEntry
        {
            EntryId = entryId is { } id && id != Guid.Empty ? id : Guid.NewGuid(),
            ProductId = productId,
            BatchNumber = batchNumber.Trim(),
            ExpiryDate = expiryDate,
            TabletsPerStrip = tabletsPerStrip,
            DeltaTablets = deltaTablets,
            Type = type,
            ReferenceDocNo = referenceDocNo.Trim(),
            CreatedAtUtc = createdAtUtc.ToUniversalTime(),
            ComplianceSnapshot = complianceSnapshot?.Snapshot()
        };
    }
}
