using Chandanala.ERP.Domain.Common.Base;
namespace Chandanala.ERP.Domain.Operations.Entities;

public static class StockTransactionType
{
    public const string PurchaseIn = "PurchaseIn";
    public const string SaleOut = "SaleOut";
    public const string AdjustmentIn = "AdjustmentIn";
    public const string AdjustmentOut = "AdjustmentOut";
    public const string ReturnIn = "ReturnIn";
    public const string ReturnOut = "ReturnOut";
}
public sealed class StockTransaction : AuditableEntity
{
    private StockTransaction() { }
    public Guid MedicineId { get; private set; }
    public Guid BatchId { get; private set; }
    public string TransactionType { get; private set; } = string.Empty;
    public int QuantityChange { get; private set; }
    public int BalanceAfter { get; private set; }
    public string? ReferenceType { get; private set; }
    public Guid? ReferenceId { get; private set; }
    public string? ReferenceNumber { get; private set; }
    public string? Remarks { get; private set; }
    public DateTime OccurredAtUtc { get; private set; } = DateTime.UtcNow;
    public Batch? Batch { get; private set; }
    public static StockTransaction Record(
        Guid medicineId,
        Guid batchId,
        string transactionType,
        int quantityChange,
        int balanceAfter,
        string? referenceType = null,
        Guid? referenceId = null,
        string? referenceNumber = null,
        string? remarks = null)
    {
        if (string.IsNullOrWhiteSpace(transactionType))
            throw new ArgumentException("Transaction type is required.");
        return new StockTransaction
        {
            MedicineId = medicineId,
            BatchId = batchId,
            TransactionType = transactionType.Trim(),
            QuantityChange = quantityChange,
            BalanceAfter = balanceAfter,
            ReferenceType = referenceType?.Trim(),
            ReferenceId = referenceId,
            ReferenceNumber = referenceNumber?.Trim(),
            Remarks = remarks?.Trim(),
            OccurredAtUtc = DateTime.UtcNow
        };
    }
}
