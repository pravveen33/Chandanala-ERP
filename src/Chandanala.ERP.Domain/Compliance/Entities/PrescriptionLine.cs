using Chandanala.ERP.Domain.Common.Base;

namespace Chandanala.ERP.Domain.Compliance.Entities;

public sealed class PrescriptionLine : BaseEntity
{
    private PrescriptionLine()
    {
    }

    public Guid PrescriptionId { get; private set; }

    public Guid MedicineId { get; private set; }

    public string MedicineNameSnapshot { get; private set; } = string.Empty;

    public string? StrengthSnapshot { get; private set; }

    public string? DosageInstructions { get; private set; }

    public decimal QuantityPrescribed { get; private set; }

    public decimal QuantityDispensed { get; private set; }

    public decimal RemainingQuantity => QuantityPrescribed - QuantityDispensed;

    public static PrescriptionLine Create(
        Guid prescriptionId,
        Guid medicineId,
        string medicineNameSnapshot,
        decimal quantityPrescribed,
        string? strengthSnapshot = null,
        string? dosageInstructions = null)
    {
        if (prescriptionId == Guid.Empty)
            throw new ArgumentException("PrescriptionId is required.", nameof(prescriptionId));

        if (medicineId == Guid.Empty)
            throw new ArgumentException("MedicineId is required.", nameof(medicineId));

        if (string.IsNullOrWhiteSpace(medicineNameSnapshot))
            throw new ArgumentException("MedicineNameSnapshot is required.", nameof(medicineNameSnapshot));

        if (quantityPrescribed <= 0m)
            throw new ArgumentOutOfRangeException(nameof(quantityPrescribed), "QuantityPrescribed must be greater than zero.");

        return new PrescriptionLine
        {
            PrescriptionId = prescriptionId,
            MedicineId = medicineId,
            MedicineNameSnapshot = medicineNameSnapshot.Trim(),
            StrengthSnapshot = string.IsNullOrWhiteSpace(strengthSnapshot) ? null : strengthSnapshot.Trim(),
            DosageInstructions = string.IsNullOrWhiteSpace(dosageInstructions) ? null : dosageInstructions.Trim(),
            QuantityPrescribed = quantityPrescribed,
            QuantityDispensed = 0m
        };
    }

    public void RecordDispense(decimal qty)
    {
        if (qty <= 0m)
            throw new ArgumentOutOfRangeException(nameof(qty), "Dispense quantity must be greater than zero.");

        if (qty > RemainingQuantity)
            throw new InvalidOperationException(
                $"Cannot dispense {qty}; only {RemainingQuantity} remaining on prescription line.");

        QuantityDispensed += qty;
    }
}
