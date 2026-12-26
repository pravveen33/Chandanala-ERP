using Chandanala.ERP.Domain.Common.Base;

namespace Chandanala.ERP.Domain.Operations.Entities;

public sealed class SalesReturnItem : BaseEntity
{
    private SalesReturnItem()
    {
    }

    public Guid SalesReturnId { get; private set; }

    public Guid MedicineId { get; private set; }

    public Guid BatchId { get; private set; }

    public string BatchNumber { get; private set; } = string.Empty;

    public decimal Quantity { get; private set; }

    public decimal UnitRate { get; private set; }

    public decimal GstAmount { get; private set; }

    public decimal LineTotal { get; private set; }

    internal static SalesReturnItem Create(
        Guid salesReturnId,
        Guid medicineId,
        Guid batchId,
        string batchNumber,
        decimal quantity,
        decimal unitRate,
        decimal gstAmount,
        decimal lineTotal)
    {
        if (salesReturnId == Guid.Empty)
            throw new ArgumentException("SalesReturnId is required.", nameof(salesReturnId));

        if (medicineId == Guid.Empty)
            throw new ArgumentException("MedicineId is required.", nameof(medicineId));

        if (batchId == Guid.Empty)
            throw new ArgumentException("BatchId is required.", nameof(batchId));

        if (string.IsNullOrWhiteSpace(batchNumber))
            throw new ArgumentException("BatchNumber is required.", nameof(batchNumber));

        if (quantity <= 0m)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity must be greater than zero.");

        if (unitRate < 0m || gstAmount < 0m || lineTotal <= 0m)
            throw new ArgumentOutOfRangeException(nameof(lineTotal), "Item monetary values must be valid.");

        return new SalesReturnItem
        {
            SalesReturnId = salesReturnId,
            MedicineId = medicineId,
            BatchId = batchId,
            BatchNumber = batchNumber.Trim(),
            Quantity = quantity,
            UnitRate = unitRate,
            GstAmount = gstAmount,
            LineTotal = lineTotal
        };
    }
}
