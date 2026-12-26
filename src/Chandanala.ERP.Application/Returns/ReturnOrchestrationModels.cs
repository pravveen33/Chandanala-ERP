using Chandanala.ERP.Domain.Finance.Enums;

namespace Chandanala.ERP.Application.Returns;

public sealed record SalesReturnLineInput(
    Guid MedicineId,
    Guid BatchId,
    string BatchNumber,
    decimal Quantity,
    decimal UnitRate,
    decimal GstAmount,
    decimal LineTotal);

public sealed record ProcessSalesReturnRequest(
    string ReturnNumber,
    Guid OriginalSaleId,
    Guid CustomerId,
    DateOnly ReturnDate,
    string Reason,
    string ApprovedBy,
    DateTimeOffset ApprovedAtUtc,
    NoteDocumentCategory DocumentCategory,
    IReadOnlyList<SalesReturnLineInput> Items);

public sealed record ProcessSalesReturnResult(
    Guid SalesReturnId,
    string ReturnNumber,
    Guid CreditNoteId,
    string CreditNoteNumber,
    decimal TotalAmount,
    IReadOnlyList<Guid> StockTransactionIds);

public sealed record PurchaseReturnLineInput(
    Guid MedicineId,
    Guid BatchId,
    string BatchNumber,
    decimal Quantity,
    decimal UnitRate,
    decimal GstAmount,
    decimal LineTotal);

public sealed record ProcessPurchaseReturnRequest(
    string ReturnNumber,
    Guid OriginalPurchaseId,
    DateOnly ReturnDate,
    string Reason,
    string ApprovedBy,
    DateTimeOffset ApprovedAtUtc,
    NoteDocumentCategory DocumentCategory,
    IReadOnlyList<PurchaseReturnLineInput> Items);

public sealed record ProcessPurchaseReturnResult(
    Guid PurchaseReturnId,
    string ReturnNumber,
    Guid CreditNoteId,
    string CreditNoteNumber,
    decimal TotalAmount,
    IReadOnlyList<Guid> StockTransactionIds);
