using System.Globalization;
using System.Text.Json;
using Chandanala.ERP.Application.DocIntel.Models;
using Chandanala.ERP.Domain.DocIntel.Entities;
using Chandanala.ERP.Domain.DocIntel.Enums;
using Chandanala.ERP.Domain.Finance.Enums;

namespace Chandanala.ERP.Application.DocIntel.Mappers;

public sealed class CommitmentProposalMapper
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public DocumentProposal MapToProposal(
        OcrRun ocrRun,
        IReadOnlyList<OcrTextBlock> blocks,
        DocumentType documentType = DocumentType.ChitReceipt)
    {
        ArgumentNullException.ThrowIfNull(ocrRun);
        ArgumentNullException.ThrowIfNull(blocks);

        var organisationName = OcrParsingHelper.ExtractStringField(
            "OrganisationName",
            blocks,
            "Organisation", "Organization", "Company", "Chit Fund", "Sangam", "సంగం", "సంస్థ", "संगठन");

        var receiptNumber = OcrParsingHelper.ExtractStringField(
            "ReceiptNumber",
            blocks,
            "Receipt No", "Receipt Number", "రసీదు నం", "रसीद नंबर");

        var accountOrMemberNumber = OcrParsingHelper.ExtractStringField(
            "AccountOrMemberNumber",
            blocks,
            "Member No", "Account No", "Ticket No", "Group No", "Assessment No", "సభ్యత్వ సంఖ్య");

        var paymentPeriod = OcrParsingHelper.ExtractStringField(
            "PaymentPeriod",
            blocks,
            "Period", "Month", "Billing Period", "నెల");

        var instalmentNumber = ExtractInstalmentNumber(blocks);

        var amountDue = OcrParsingHelper.ExtractCurrencyField(
            "AmountDue",
            blocks,
            "Amount Due", "Due Amount", "Instalment Amount", "Installment Amount");

        var amountPaid = OcrParsingHelper.ExtractCurrencyField(
            "AmountPaid",
            blocks,
            "Amount Paid", "Paid Amount", "Paid", "చెల్లించిన మొత్తం", "भुगतान राशि");

        var paymentDate = OcrParsingHelper.ExtractDateField(
            "PaymentDate",
            blocks,
            "Payment Date", "Date", "తేదీ", "दिनांक");

        var transactionRef = OcrParsingHelper.ExtractStringField(
            "TransactionRef",
            blocks,
            "Transaction Ref", "UTR", "UPI Ref", "Ref No", "Reference");

        var fullText = OcrParsingHelper.JoinAllText(blocks);
        var commitmentType = DetectCommitmentType(documentType, fullText);
        var ownershipScope = ExtractedField<OwnershipScope?>.Missing("OwnershipScopeCandidate");

        var payload = new CommitmentProposalPayload(
            OrganisationName: organisationName,
            CommitmentTypeCandidate: commitmentType,
            OwnershipScopeCandidate: ownershipScope,
            ReceiptNumber: receiptNumber,
            AccountOrMemberNumber: accountOrMemberNumber,
            PaymentPeriod: paymentPeriod,
            InstalmentNumber: instalmentNumber,
            AmountDue: amountDue,
            AmountPaid: amountPaid,
            PaymentDate: paymentDate,
            TransactionRef: transactionRef,
            RequiresManualScopeCheck: true);

        var json = JsonSerializer.Serialize(payload, JsonOptions);

        return DocumentProposal.Create(
            documentId: ocrRun.DocumentId,
            ocrRunId: ocrRun.Id,
            documentType: documentType,
            proposedPayloadJson: json,
            overallConfidence: ocrRun.AverageConfidence);
    }

    private static ExtractedField<int?> ExtractInstalmentNumber(IReadOnlyList<OcrTextBlock> blocks)
    {
        var (original, value, block) = OcrParsingHelper.ExtractLabeledField(
            blocks,
            "Instalment No", "Installment No", "Instalment", "Installment");

        if (block is null)
            return ExtractedField<int?>.Missing("InstalmentNumber");

        if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var num) && num > 0)
        {
            return new ExtractedField<int?>(
                "InstalmentNumber",
                original,
                num,
                block.Confidence,
                block.BlockId,
                FieldValidationStatus.Valid);
        }

        return ExtractedField<int?>.Unreadable("InstalmentNumber", original, block.Confidence, block.BlockId);
    }

    private static ExtractedField<CommitmentType?> DetectCommitmentType(DocumentType documentType, string fullText)
    {
        if (ContainsAny(fullText, "water", "నీరు", "నీటి బిల్లు", "జల", "पानी", "जल")
            || ContainsAny(fullText, "property tax", "house tax", "ఆస్తి పన్ను", "संपत्ति कर"))
        {
            return new ExtractedField<CommitmentType?>(
                "CommitmentTypeCandidate",
                null,
                null,
                0m,
                null,
                FieldValidationStatus.Invalid);
        }

        CommitmentType? candidate = documentType switch
        {
            DocumentType.ChitReceipt => CommitmentType.Chit,
            DocumentType.SagamReceipt => CommitmentType.Sagam,
            DocumentType.CorporationBill => CommitmentType.Corporation,
            DocumentType.ElectricityBill => CommitmentType.Electricity,
            _ => DetectCommitmentTypeFromText(fullText)
        };

        if (candidate is null)
            return ExtractedField<CommitmentType?>.Missing("CommitmentTypeCandidate");

        return new ExtractedField<CommitmentType?>(
            "CommitmentTypeCandidate",
            null,
            candidate,
            0.80m,
            null,
            FieldValidationStatus.Valid);
    }

    private static CommitmentType? DetectCommitmentTypeFromText(string fullText) => fullText switch
    {
        var s when ContainsAny(s, "chit", "చిట్", "चिट") => CommitmentType.Chit,
        var s when ContainsAny(s, "sangam", "sagam", "సంగం") => CommitmentType.Sagam,
        var s when ContainsAny(s, "corporation") => CommitmentType.Corporation,
        var s when ContainsAny(s, "electricity", "power", "విద్యుత్", "बिजली") => CommitmentType.Electricity,
        var s when ContainsAny(s, "internet", "broadband") => CommitmentType.Internet,
        var s when ContainsAny(s, "mobile") => CommitmentType.Mobile,
        var s when ContainsAny(s, "phone", "telephone") => CommitmentType.Phone,
        var s when ContainsAny(s, "pharmacist") => CommitmentType.PharmacistFee,
        var s when ContainsAny(s, "stationery") => CommitmentType.Stationery,
        var s when ContainsAny(s, "ca fee", "chartered accountant") => CommitmentType.CaFee,
        var s when ContainsAny(s, "vehicle maintenance") => CommitmentType.VehicleMaintenance,
        var s when ContainsAny(s, "petrol", "fuel") => CommitmentType.Petrol,
        var s when ContainsAny(s, "labour tax", "labor tax") => CommitmentType.LabourTax,
        var s when ContainsAny(s, "trade license", "trade licence") => CommitmentType.TradeLicenseFee,
        var s when ContainsAny(s, "house rent") => CommitmentType.HouseRent,
        var s when ContainsAny(s, "store rent", "shop rent") => CommitmentType.StoreRent,
        var s when ContainsAny(s, "godown rent", "warehouse rent") => CommitmentType.GodownRent,
        _ => null
    };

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
