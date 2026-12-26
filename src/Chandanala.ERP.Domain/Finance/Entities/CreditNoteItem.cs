using Chandanala.ERP.Domain.Common.Base;

namespace Chandanala.ERP.Domain.Finance.Entities;

public sealed class CreditNoteItem : BaseEntity
{
    private CreditNoteItem()
    {
    }

    public Guid CreditNoteId { get; private set; }

    public Guid MedicineId { get; private set; }

    public Guid? BatchId { get; private set; }

    public string? BatchNumber { get; private set; }

    public decimal Quantity { get; private set; }

    public decimal UnitRate { get; private set; }

    public decimal GstAmount { get; private set; }

    public decimal LineTotal { get; private set; }

    internal static CreditNoteItem Create(
        Guid creditNoteId,
        Guid medicineId,
        Guid? batchId,
        string? batchNumber,
        decimal quantity,
        decimal unitRate,
        decimal gstAmount,
        decimal lineTotal)
    {
        if (creditNoteId == Guid.Empty)
            throw new ArgumentException("CreditNoteId is required.", nameof(creditNoteId));

        if (medicineId == Guid.Empty)
            throw new ArgumentException("MedicineId is required.", nameof(medicineId));

        if (quantity <= 0m)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity must be greater than zero.");

        if (unitRate < 0m || gstAmount < 0m || lineTotal <= 0m)
            throw new ArgumentOutOfRangeException(nameof(lineTotal), "Item monetary values must be valid.");

        return new CreditNoteItem
        {
            CreditNoteId = creditNoteId,
            MedicineId = medicineId,
            BatchId = batchId == Guid.Empty ? null : batchId,
            BatchNumber = string.IsNullOrWhiteSpace(batchNumber) ? null : batchNumber.Trim(),
            Quantity = quantity,
            UnitRate = unitRate,
            GstAmount = gstAmount,
            LineTotal = lineTotal
        };
    }
}
