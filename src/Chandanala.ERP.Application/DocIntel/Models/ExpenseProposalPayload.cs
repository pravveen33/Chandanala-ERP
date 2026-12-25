using Chandanala.ERP.Domain.Finance.Enums;

namespace Chandanala.ERP.Application.DocIntel.Models;

public sealed record ExpenseProposalPayload(
    ExtractedField<string?> VendorName,
    ExtractedField<string?> BillNumber,
    ExtractedField<DateOnly?> BillDate,
    ExtractedField<string?> SuggestedExpenseAccountCode,
    ExtractedField<GstTreatment?> GstTreatmentCandidate,
    ExtractedField<string?> SupplierGstin,
    ExtractedField<decimal?> TaxableAmount,
    ExtractedField<decimal?> GstRatePercent,
    ExtractedField<decimal?> CgstAmount,
    ExtractedField<decimal?> SgstAmount,
    ExtractedField<decimal?> IgstAmount,
    ExtractedField<decimal?> TotalAmount,
    ExtractedField<ExpensePaymentMode?> PaymentModeCandidate,
    ExtractedField<string?> TaxMode,
    string? DuplicateKey);
