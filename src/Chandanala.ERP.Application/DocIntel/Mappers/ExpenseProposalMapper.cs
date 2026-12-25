using System.Text.Json;
using Chandanala.ERP.Application.DocIntel.Models;
using Chandanala.ERP.Domain.DocIntel.Entities;
using Chandanala.ERP.Domain.DocIntel.Enums;
using Chandanala.ERP.Domain.Finance.Enums;

namespace Chandanala.ERP.Application.DocIntel.Mappers;

public sealed class ExpenseProposalMapper
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public DocumentProposal MapToProposal(
        OcrRun ocrRun,
        IReadOnlyList<OcrTextBlock> blocks,
        DocumentType documentType = DocumentType.ExpenseBill)
    {
        ArgumentNullException.ThrowIfNull(ocrRun);
        ArgumentNullException.ThrowIfNull(blocks);

        var vendorName = OcrParsingHelper.ExtractStringField(
            "VendorName",
            blocks,
            "Vendor", "Supplier", "Paid To", "Payee", "విక్రేత", "వెండర్", "विक्रेता", "दुकान");

        var billNumber = OcrParsingHelper.ExtractStringField(
            "BillNumber",
            blocks,
            "Bill No", "Bill Number", "Invoice No", "Invoice Number", "Receipt No", "బిల్లు నం", "बिल नंबर");

        var billDate = OcrParsingHelper.ExtractDateField(
            "BillDate",
            blocks,
            "Bill Date", "Invoice Date", "Date", "తేదీ", "दिनांक");

        var supplierGstin = ExtractGstin(blocks);

        var taxableAmount = OcrParsingHelper.ExtractCurrencyField(
            "TaxableAmount",
            blocks,
            "Taxable Amount", "Taxable", "Subtotal", "Sub Total");

        var gstRatePercent = OcrParsingHelper.ExtractPercentField(
            "GstRatePercent",
            blocks,
            "GST Rate", "GST %", "Tax Rate");

        var cgstAmount = OcrParsingHelper.ExtractCurrencyField("CgstAmount", blocks, "CGST");
        var sgstAmount = OcrParsingHelper.ExtractCurrencyField("SgstAmount", blocks, "SGST");
        var igstAmount = OcrParsingHelper.ExtractCurrencyField("IgstAmount", blocks, "IGST");
        var totalAmount = OcrParsingHelper.ExtractCurrencyField(
            "TotalAmount",
            blocks,
            "Total Amount", "Grand Total", "Net Total", "Total", "మొత్తం", "कुल राशि");

        totalAmount = ValidateGstArithmetic(taxableAmount, cgstAmount, sgstAmount, igstAmount, totalAmount);

        var fullText = OcrParsingHelper.JoinAllText(blocks);
        var resolvedDocType = ResolveDocumentType(documentType, fullText);
        var suggestedAccountCode = SuggestExpenseAccountCode(fullText);
        var paymentMode = DetectPaymentMode(blocks, fullText);
        var gstTreatment = DetectGstTreatment(supplierGstin, cgstAmount, sgstAmount, igstAmount);
        var taxMode = DetectTaxMode(fullText, gstTreatment.NormalizedValue);

        string? duplicateKey = null;
        if (!string.IsNullOrWhiteSpace(supplierGstin.NormalizedValue)
            && !string.IsNullOrWhiteSpace(billNumber.NormalizedValue)
            && billDate.NormalizedValue.HasValue)
        {
            var fy = OcrParsingHelper.ComputeIndianFiscalYearCode(billDate.NormalizedValue.Value);
            duplicateKey = $"{supplierGstin.NormalizedValue}|{billNumber.NormalizedValue}|{fy}";
        }

        var payload = new ExpenseProposalPayload(
            VendorName: vendorName,
            BillNumber: billNumber,
            BillDate: billDate,
            SuggestedExpenseAccountCode: suggestedAccountCode,
            GstTreatmentCandidate: gstTreatment,
            SupplierGstin: supplierGstin,
            TaxableAmount: taxableAmount,
            GstRatePercent: gstRatePercent,
            CgstAmount: cgstAmount,
            SgstAmount: sgstAmount,
            IgstAmount: igstAmount,
            TotalAmount: totalAmount,
            PaymentModeCandidate: paymentMode,
            TaxMode: taxMode,
            DuplicateKey: duplicateKey);

        var json = JsonSerializer.Serialize(payload, JsonOptions);

        return DocumentProposal.Create(
            documentId: ocrRun.DocumentId,
            ocrRunId: ocrRun.Id,
            documentType: resolvedDocType,
            proposedPayloadJson: json,
            overallConfidence: ocrRun.AverageConfidence);
    }

    private static ExtractedField<string?> ExtractGstin(IReadOnlyList<OcrTextBlock> blocks)
    {
        var (original, value, block) = OcrParsingHelper.ExtractLabeledField(blocks, "GSTIN", "Supplier GSTIN", "GST No");
        if (block is not null && !string.IsNullOrWhiteSpace(value))
        {
            var match = OcrParsingHelper.GstinRegex().Match(value);
            if (match.Success)
            {
                return new ExtractedField<string?>(
                    "SupplierGstin",
                    original,
                    match.Value.ToUpperInvariant(),
                    block.Confidence,
                    block.BlockId,
                    FieldValidationStatus.Valid);
            }

            return ExtractedField<string?>.Unreadable("SupplierGstin", original, block.Confidence, block.BlockId);
        }

        foreach (var b in blocks)
        {
            var match = OcrParsingHelper.GstinRegex().Match(b.Text);
            if (match.Success)
            {
                return new ExtractedField<string?>(
                    "SupplierGstin",
                    match.Value,
                    match.Value.ToUpperInvariant(),
                    b.Confidence,
                    b.BlockId,
                    FieldValidationStatus.Valid);
            }
        }

        return ExtractedField<string?>.Missing("SupplierGstin");
    }

    private static ExtractedField<decimal?> ValidateGstArithmetic(
        ExtractedField<decimal?> taxableAmount,
        ExtractedField<decimal?> cgstAmount,
        ExtractedField<decimal?> sgstAmount,
        ExtractedField<decimal?> igstAmount,
        ExtractedField<decimal?> totalAmount)
    {
        if (!taxableAmount.NormalizedValue.HasValue || !totalAmount.NormalizedValue.HasValue)
            return totalAmount;

        var hasAnyGst = cgstAmount.NormalizedValue.HasValue
            || sgstAmount.NormalizedValue.HasValue
            || igstAmount.NormalizedValue.HasValue;

        if (!hasAnyGst)
            return totalAmount;

        var computedTotal = taxableAmount.NormalizedValue.Value
            + (cgstAmount.NormalizedValue ?? 0m)
            + (sgstAmount.NormalizedValue ?? 0m)
            + (igstAmount.NormalizedValue ?? 0m);

        if (Math.Abs(computedTotal - totalAmount.NormalizedValue.Value) > 0.05m)
        {
            return totalAmount with { ValidationStatus = FieldValidationStatus.Conflict };
        }

        return totalAmount;
    }

    private static DocumentType ResolveDocumentType(DocumentType requested, string fullText)
    {
        if (ContainsAny(fullText, "water", "నీరు", "నీటి బిల్లు", "జల", "पानी", "जल"))
            return DocumentType.ExpenseBill;

        if (ContainsAny(fullText, "property tax", "house tax", "ఆస్తి పన్ను", "संपत्ति कर"))
            return DocumentType.Other;

        return requested;
    }

    private static ExtractedField<string?> SuggestExpenseAccountCode(string fullText)
    {
        if (ContainsAny(fullText, "water", "నీరు", "నీటి బిల్లు", "జల", "पानी", "जल"))
            return new ExtractedField<string?>("SuggestedExpenseAccountCode", null, "6035", 0.85m, null, FieldValidationStatus.Valid);

        if (ContainsAny(fullText, "property tax", "house tax", "municipal", "ఆస్తి పన్ను", "संपत्ति कर"))
            return new ExtractedField<string?>("SuggestedExpenseAccountCode", null, "6390", 0.85m, null, FieldValidationStatus.Valid);

        if (ContainsAny(fullText, "electricity", "power", "tgspdcl", "tsspdcl", "విద్యుత్", "बिजली"))
            return new ExtractedField<string?>("SuggestedExpenseAccountCode", null, "6030", 0.85m, null, FieldValidationStatus.Valid);

        if (ContainsAny(fullText, "rent", "అద్దె", "किराया"))
            return new ExtractedField<string?>("SuggestedExpenseAccountCode", null, "6010", 0.85m, null, FieldValidationStatus.Valid);

        return ExtractedField<string?>.Missing("SuggestedExpenseAccountCode");
    }

    private static ExtractedField<ExpensePaymentMode?> DetectPaymentMode(IReadOnlyList<OcrTextBlock> blocks, string fullText)
    {
        var (original, value, block) = OcrParsingHelper.ExtractLabeledField(blocks, "Payment Mode", "Paid Via", "Mode");
        var textToInspect = value ?? fullText;

        ExpensePaymentMode? mode = textToInspect switch
        {
            var s when ContainsAny(s, "upi", "gpay", "phonepe", "paytm") => ExpensePaymentMode.Upi,
            var s when ContainsAny(s, "cash", "నగదు", "नकद") => ExpensePaymentMode.Cash,
            var s when ContainsAny(s, "neft") => ExpensePaymentMode.Neft,
            var s when ContainsAny(s, "rtgs") => ExpensePaymentMode.Rtgs,
            var s when ContainsAny(s, "imps") => ExpensePaymentMode.Imps,
            var s when ContainsAny(s, "cheque", "check") => ExpensePaymentMode.Cheque,
            var s when ContainsAny(s, "bank", "transfer") => ExpensePaymentMode.BankTransfer,
            _ => null
        };

        if (mode is null)
            return ExtractedField<ExpensePaymentMode?>.Missing("PaymentModeCandidate");

        return new ExtractedField<ExpensePaymentMode?>(
            "PaymentModeCandidate",
            original,
            mode,
            block?.Confidence ?? 0.75m,
            block?.BlockId,
            FieldValidationStatus.Valid);
    }

    private static ExtractedField<GstTreatment?> DetectGstTreatment(
        ExtractedField<string?> supplierGstin,
        ExtractedField<decimal?> cgst,
        ExtractedField<decimal?> sgst,
        ExtractedField<decimal?> igst)
    {
        var hasGstAmount = (cgst.NormalizedValue ?? 0m) > 0m
            || (sgst.NormalizedValue ?? 0m) > 0m
            || (igst.NormalizedValue ?? 0m) > 0m;

        if (!hasGstAmount)
        {
            return new ExtractedField<GstTreatment?>(
                "GstTreatmentCandidate",
                null,
                GstTreatment.NoGst,
                0.75m,
                null,
                FieldValidationStatus.Valid);
        }

        var candidate = !string.IsNullOrWhiteSpace(supplierGstin.NormalizedValue)
            ? GstTreatment.EligibleItc
            : GstTreatment.IneligibleItc;

        return new ExtractedField<GstTreatment?>(
            "GstTreatmentCandidate",
            supplierGstin.OriginalText,
            candidate,
            0.80m,
            supplierGstin.SourceBlockId,
            FieldValidationStatus.Valid);
    }

    private static ExtractedField<string?> DetectTaxMode(string fullText, GstTreatment? treatment)
    {
        if (treatment is GstTreatment.NoGst or GstTreatment.Exempt)
        {
            return new ExtractedField<string?>("TaxMode", null, "Non-GST", 0.75m, null, FieldValidationStatus.Valid);
        }

        var mode = ContainsAny(fullText, "inclusive", "incl") ? "Inclusive" : "Exclusive";
        return new ExtractedField<string?>("TaxMode", null, mode, 0.70m, null, FieldValidationStatus.Valid);
    }

    private static bool ContainsAny(string text, params string[] needles)
    {
        foreach (var needle in needles)
        {
            if (text.Contains(needle, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }
}
