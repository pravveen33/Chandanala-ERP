namespace Chandanala.ERP.Application.Operations.Sales;

public sealed record DraftOrderLineInput(
    Guid MedicineId,
    Guid BatchId,
    string BatchNumber,
    int Quantity,
    decimal UnitPrice,
    decimal Mrp,
    decimal DiscountPercentage,
    decimal GstPercentage,
    decimal LineTotal,
    decimal? CostRateSnapshot = null,
    string? SoldUnitLabel = null,
    decimal? ConversionFactor = null);

public sealed record SaveDraftOrderRequest(
    string DraftNumber,
    DateOnly OrderDate,
    decimal Subtotal,
    decimal DiscountAmount,
    decimal GstAmount,
    decimal RoundOff,
    decimal GrandTotal,
    string PaymentMode,
    string? CustomerName,
    string? CustomerPhone,
    string? DoctorName,
    string? Remarks,
    IReadOnlyList<DraftOrderLineInput> Lines);

public sealed record ConvertDraftToSaleRequest(
    Guid DraftSaleId,
    string InvoiceNumber,
    string PostedBy,
    DateOnly AsOfDate,
    Guid? CustomerId = null,
    decimal? CreditLimit = null,
    decimal? CurrentOutstanding = null,
    bool IsWholesale = true,
    bool IsInterState = false,
    IReadOnlyDictionary<Guid, int>? BaseUnitsBySaleItemId = null,
    bool IsCreditHold = false,
    int? CreditDays = null,
    DateOnly? OldestUnpaidInvoiceDueDate = null,
    string? DrugLicenseNumber = null,
    DateOnly? DrugLicenseExpiryDate = null,
    bool RequireDrugLicense = false);

public sealed record ConvertDraftToSaleResult(
    Guid SaleId,
    string InvoiceNumber,
    Guid JournalEntryId,
    string VoucherNumber,
    decimal GrandTotal);
