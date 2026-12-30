using Chandanala.ERP.Domain.Common.Base;

namespace Chandanala.ERP.Domain.Operations.Entities;

public enum StockReservationStatus
{
    Active = 1,
    Released = 2,
    Consumed = 3,
    Expired = 4
}

public sealed class StockReservation : AuditableEntity
{
    private StockReservation()
    {
    }

    public Guid BatchId { get; private set; }

    public Guid? LocationId { get; private set; }

    public string ReferenceType { get; private set; } = string.Empty;

    public string ReferenceId { get; private set; } = string.Empty;

    public int Quantity { get; private set; }

    public StockReservationStatus Status { get; private set; } = StockReservationStatus.Active;

    public DateTime ExpiresAtUtc { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    // Mapped to PostgreSQL system column xmin in EF configuration
    public uint RowVersion { get; private set; }

    public static StockReservation Create(
        Guid batchId,
        string referenceType,
        string referenceId,
        int quantity,
        DateTime expiresAtUtc,
        DateTime createdAtUtc,
        Guid? locationId = null,
        Guid? id = null)
    {
        if (batchId == Guid.Empty)
            throw new ArgumentException("BatchId is required.", nameof(batchId));

        if (locationId == Guid.Empty)
            throw new ArgumentException("LocationId cannot be Guid.Empty.", nameof(locationId));

        if (string.IsNullOrWhiteSpace(referenceType))
            throw new ArgumentException("ReferenceType is required.", nameof(referenceType));

        if (string.IsNullOrWhiteSpace(referenceId))
            throw new ArgumentException("ReferenceId is required.", nameof(referenceId));

        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), quantity, "Reservation quantity must be greater than zero.");

        var normalizedCreated = DateTime.SpecifyKind(createdAtUtc, DateTimeKind.Utc);
        var normalizedExpires = DateTime.SpecifyKind(expiresAtUtc, DateTimeKind.Utc);
        if (normalizedExpires <= normalizedCreated)
            throw new ArgumentException("ExpiresAtUtc must be after CreatedAtUtc.", nameof(expiresAtUtc));

        return new StockReservation
        {
            Id = id is { } explicitId && explicitId != Guid.Empty ? explicitId : Guid.NewGuid(),
            BatchId = batchId,
            LocationId = locationId,
            ReferenceType = referenceType.Trim(),
            ReferenceId = referenceId.Trim(),
            Quantity = quantity,
            Status = StockReservationStatus.Active,
            ExpiresAtUtc = normalizedExpires,
            CreatedAtUtc = normalizedCreated
        };
    }

    public void Release()
    {
        EnsureActive("release");
        Status = StockReservationStatus.Released;
    }

    public void Consume()
    {
        EnsureActive("consume");
        Status = StockReservationStatus.Consumed;
    }

    public void MarkExpired(DateTime utcNow)
    {
        EnsureActive("expire");

        var normalizedNow = DateTime.SpecifyKind(utcNow, DateTimeKind.Utc);
        if (normalizedNow < ExpiresAtUtc)
            throw new InvalidOperationException("Cannot expire a reservation before ExpiresAtUtc.");

        Status = StockReservationStatus.Expired;
    }

    private void EnsureActive(string action)
    {
        if (Status != StockReservationStatus.Active)
            throw new InvalidOperationException($"Cannot {action} reservation in status '{Status}'.");
    }
}
