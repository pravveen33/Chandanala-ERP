using Chandanala.ERP.Domain.Common.Base;

namespace Chandanala.ERP.Domain.Operations.Entities;

public enum StockTransferStatus
{
    Draft = 1,
    Dispatched = 2,
    Received = 3,
    Cancelled = 4
}

public sealed class StockTransfer : AuditableEntity
{
    private readonly List<StockTransferLine> _lines = [];

    private StockTransfer()
    {
    }

    public string TransferNumber { get; private set; } = string.Empty;

    public Guid FromLocationId { get; private set; }

    public Guid ToLocationId { get; private set; }

    public StockTransferStatus Status { get; private set; } = StockTransferStatus.Draft;

    public string? Notes { get; private set; }

    public DateTime? DispatchedAtUtc { get; private set; }

    public DateTime? ReceivedAtUtc { get; private set; }

    public DateTime? CancelledAtUtc { get; private set; }

    public IReadOnlyCollection<StockTransferLine> Lines => _lines.AsReadOnly();

    // Mapped to PostgreSQL system column xmin in EF configuration
    public uint RowVersion { get; private set; }

    public static StockTransfer Create(
        string transferNumber,
        Guid fromLocationId,
        Guid toLocationId,
        string? notes = null,
        Guid? id = null)
    {
        if (string.IsNullOrWhiteSpace(transferNumber))
            throw new ArgumentException("TransferNumber is required.", nameof(transferNumber));

        if (fromLocationId == Guid.Empty)
            throw new ArgumentException("FromLocationId is required.", nameof(fromLocationId));

        if (toLocationId == Guid.Empty)
            throw new ArgumentException("ToLocationId is required.", nameof(toLocationId));

        if (fromLocationId == toLocationId)
            throw new ArgumentException("FromLocationId and ToLocationId must be different.", nameof(toLocationId));

        return new StockTransfer
        {
            Id = id is { } explicitId && explicitId != Guid.Empty ? explicitId : Guid.NewGuid(),
            TransferNumber = transferNumber.Trim().ToUpperInvariant(),
            FromLocationId = fromLocationId,
            ToLocationId = toLocationId,
            Status = StockTransferStatus.Draft,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim()
        };
    }

    public StockTransferLine AddLine(Guid batchId, int quantity)
    {
        if (Status != StockTransferStatus.Draft)
            throw new InvalidOperationException($"Cannot modify lines on transfer in status '{Status}'.");

        if (batchId == Guid.Empty)
            throw new ArgumentException("BatchId is required.", nameof(batchId));

        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), quantity, "Transfer quantity must be greater than zero.");

        if (_lines.Any(l => l.BatchId == batchId))
            throw new InvalidOperationException($"Batch '{batchId}' is already added to transfer '{TransferNumber}'.");

        var line = StockTransferLine.Create(Id, batchId, quantity);
        _lines.Add(line);
        return line;
    }

    public void Dispatch(DateTime utcNow)
    {
        if (Status != StockTransferStatus.Draft)
            throw new InvalidOperationException($"Cannot dispatch transfer in status '{Status}'.");

        if (_lines.Count == 0)
            throw new InvalidOperationException("Cannot dispatch a stock transfer with no lines.");

        DispatchedAtUtc = DateTime.SpecifyKind(utcNow, DateTimeKind.Utc);
        Status = StockTransferStatus.Dispatched;
    }

    public void MarkReceived(DateTime utcNow)
    {
        if (Status != StockTransferStatus.Dispatched)
            throw new InvalidOperationException($"Cannot mark transfer received in status '{Status}'.");

        foreach (var line in _lines)
        {
            var remaining = line.Quantity - line.ReceivedQuantity;
            if (remaining > 0)
                line.RecordReceipt(remaining);
        }

        ReceivedAtUtc = DateTime.SpecifyKind(utcNow, DateTimeKind.Utc);
        Status = StockTransferStatus.Received;
    }

    public void Cancel(DateTime utcNow)
    {
        if (Status != StockTransferStatus.Draft)
            throw new InvalidOperationException($"Cannot cancel transfer in status '{Status}'.");

        CancelledAtUtc = DateTime.SpecifyKind(utcNow, DateTimeKind.Utc);
        Status = StockTransferStatus.Cancelled;
    }
}

public sealed class StockTransferLine : AuditableEntity
{
    private StockTransferLine()
    {
    }

    public Guid StockTransferId { get; private set; }

    public Guid BatchId { get; private set; }

    public int Quantity { get; private set; }

    public int ReceivedQuantity { get; private set; }

    internal static StockTransferLine Create(Guid stockTransferId, Guid batchId, int quantity)
    {
        if (stockTransferId == Guid.Empty)
            throw new ArgumentException("StockTransferId is required.", nameof(stockTransferId));

        if (batchId == Guid.Empty)
            throw new ArgumentException("BatchId is required.", nameof(batchId));

        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), quantity, "Transfer quantity must be greater than zero.");

        return new StockTransferLine
        {
            Id = Guid.NewGuid(),
            StockTransferId = stockTransferId,
            BatchId = batchId,
            Quantity = quantity,
            ReceivedQuantity = 0
        };
    }

    public void RecordReceipt(int receivedQuantity)
    {
        if (receivedQuantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(receivedQuantity), receivedQuantity, "Received quantity must be greater than zero.");

        if (ReceivedQuantity + receivedQuantity > Quantity)
            throw new InvalidOperationException($"Received quantity cannot exceed dispatched quantity ({Quantity}).");

        ReceivedQuantity += receivedQuantity;
    }
}
