using Chandanala.ERP.Domain.Common.Base;

namespace Chandanala.ERP.Domain.Operations.Entities;

public enum StockCountStatus
{
    Draft = 1,
    InProgress = 2,
    PendingApproval = 3,
    Posted = 4,
    Cancelled = 5
}

public sealed class StockCount : AuditableEntity
{
    private readonly List<StockCountItem> _items = [];

    private StockCount()
    {
    }

    public string CountNumber { get; private set; } = string.Empty;

    public Guid LocationId { get; private set; }

    public StockCountStatus Status { get; private set; } = StockCountStatus.Draft;

    public string? Notes { get; private set; }

    public DateTime? StartedAtUtc { get; private set; }

    public DateTime? PostedAtUtc { get; private set; }

    public DateTime? CancelledAtUtc { get; private set; }

    public IReadOnlyCollection<StockCountItem> Items => _items.AsReadOnly();

    // Mapped to PostgreSQL system column xmin in EF configuration
    public uint RowVersion { get; private set; }

    public static StockCount Create(
        string countNumber,
        Guid locationId,
        string? notes = null,
        Guid? id = null)
    {
        if (string.IsNullOrWhiteSpace(countNumber))
            throw new ArgumentException("CountNumber is required.", nameof(countNumber));

        if (locationId == Guid.Empty)
            throw new ArgumentException("LocationId is required.", nameof(locationId));

        return new StockCount
        {
            Id = id is { } explicitId && explicitId != Guid.Empty ? explicitId : Guid.NewGuid(),
            CountNumber = countNumber.Trim().ToUpperInvariant(),
            LocationId = locationId,
            Status = StockCountStatus.Draft,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim()
        };
    }

    public StockCountItem AddItem(Guid batchId, int systemQuantity, int countedQuantity = 0)
    {
        if (Status is not (StockCountStatus.Draft or StockCountStatus.InProgress))
            throw new InvalidOperationException($"Cannot modify items on stock count in status '{Status}'.");

        if (batchId == Guid.Empty)
            throw new ArgumentException("BatchId is required.", nameof(batchId));

        if (_items.Any(i => i.BatchId == batchId))
            throw new InvalidOperationException($"Batch '{batchId}' is already included in stock count '{CountNumber}'.");

        var item = StockCountItem.Create(Id, batchId, systemQuantity, countedQuantity);
        _items.Add(item);
        return item;
    }

    public void Start(DateTime utcNow)
    {
        if (Status != StockCountStatus.Draft)
            throw new InvalidOperationException($"Cannot start stock count in status '{Status}'.");

        StartedAtUtc = DateTime.SpecifyKind(utcNow, DateTimeKind.Utc);
        Status = StockCountStatus.InProgress;
    }

    public void SubmitForApproval()
    {
        if (Status != StockCountStatus.InProgress)
            throw new InvalidOperationException($"Cannot submit stock count for approval in status '{Status}'.");

        if (_items.Count == 0)
            throw new InvalidOperationException("Cannot submit a stock count with no items.");

        Status = StockCountStatus.PendingApproval;
    }

    public void MarkPosted(DateTime utcNow)
    {
        if (Status != StockCountStatus.PendingApproval)
            throw new InvalidOperationException($"Cannot post stock count in status '{Status}'.");

        if (_items.Count == 0)
            throw new InvalidOperationException("Cannot post a stock count with no items.");

        PostedAtUtc = DateTime.SpecifyKind(utcNow, DateTimeKind.Utc);
        Status = StockCountStatus.Posted;
    }

    public void Cancel(DateTime utcNow)
    {
        if (Status is not (StockCountStatus.Draft or StockCountStatus.InProgress))
            throw new InvalidOperationException($"Cannot cancel stock count in status '{Status}'.");

        CancelledAtUtc = DateTime.SpecifyKind(utcNow, DateTimeKind.Utc);
        Status = StockCountStatus.Cancelled;
    }
}

public sealed class StockCountItem : AuditableEntity
{
    private StockCountItem()
    {
    }

    public Guid StockCountId { get; private set; }

    public Guid BatchId { get; private set; }

    public int SystemQuantity { get; private set; }

    public int CountedQuantity { get; private set; }

    public int VarianceQuantity => CountedQuantity - SystemQuantity;

    internal static StockCountItem Create(Guid stockCountId, Guid batchId, int systemQuantity, int countedQuantity)
    {
        if (stockCountId == Guid.Empty)
            throw new ArgumentException("StockCountId is required.", nameof(stockCountId));

        if (batchId == Guid.Empty)
            throw new ArgumentException("BatchId is required.", nameof(batchId));

        if (systemQuantity < 0)
            throw new ArgumentOutOfRangeException(nameof(systemQuantity), systemQuantity, "System quantity cannot be negative.");

        if (countedQuantity < 0)
            throw new ArgumentOutOfRangeException(nameof(countedQuantity), countedQuantity, "Counted quantity cannot be negative.");

        return new StockCountItem
        {
            Id = Guid.NewGuid(),
            StockCountId = stockCountId,
            BatchId = batchId,
            SystemQuantity = systemQuantity,
            CountedQuantity = countedQuantity
        };
    }

    public void UpdateCountedQuantity(int countedQuantity)
    {
        if (countedQuantity < 0)
            throw new ArgumentOutOfRangeException(nameof(countedQuantity), countedQuantity, "Counted quantity cannot be negative.");

        CountedQuantity = countedQuantity;
    }
}
