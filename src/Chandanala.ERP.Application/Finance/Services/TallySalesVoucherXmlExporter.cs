using System.Globalization;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace Chandanala.ERP.Application.Finance.Services;

public sealed record TallyLedgerNames(
    string SalesLedger = "Sales",
    string OutputCgstLedger = "Output CGST",
    string OutputSgstLedger = "Output SGST",
    string OutputIgstLedger = "Output IGST",
    string RoundOffLedger = "Round Off");

public sealed record TallySalesVoucherExportItem(
    string InvoiceNumber,
    DateOnly InvoiceDate,
    string PartyLedgerName,
    decimal TaxableAmount,
    decimal CgstAmount,
    decimal SgstAmount,
    decimal IgstAmount,
    decimal RoundOff,
    decimal GrandTotal,
    bool IsInterState,
    string? Narration = null,
    string? PartyGstin = null);

public sealed record TallySalesVoucherExportRequest(
    string CompanyName,
    IReadOnlyList<TallySalesVoucherExportItem> Vouchers,
    TallyLedgerNames? LedgerNames = null);

public interface ITallySalesVoucherXmlExporter
{
    string ExportToXml(TallySalesVoucherExportRequest request);

    byte[] ExportToUtf8Bytes(TallySalesVoucherExportRequest request);
}

/// <summary>
/// Deterministic TallyPrime sales voucher XML exporter (UTF-8 without BOM).
/// Emits balanced ENVELOPE/TALLYMESSAGE VOUCHER XML with zero AI involvement.
/// </summary>
public sealed class TallySalesVoucherXmlExporter : ITallySalesVoucherXmlExporter
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    public byte[] ExportToUtf8Bytes(TallySalesVoucherExportRequest request)
    {
        var xml = ExportToXml(request);
        return Utf8NoBom.GetBytes(xml);
    }

    public string ExportToXml(TallySalesVoucherExportRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.CompanyName))
        {
            throw new ArgumentException("CompanyName is required for TallyPrime export.", nameof(request));
        }

        if (request.Vouchers is null || request.Vouchers.Count == 0)
        {
            throw new ArgumentException("At least one sales voucher is required for export.", nameof(request));
        }

        var ledgers = request.LedgerNames ?? new TallyLedgerNames();
        var requestData = new XElement("REQUESTDATA");

        foreach (var voucher in request.Vouchers)
        {
            requestData.Add(BuildVoucherMessage(voucher, ledgers));
        }

        var doc = new XDocument(
            new XDeclaration("1.0", "utf-8", null),
            new XElement("ENVELOPE",
                new XElement("HEADER",
                    new XElement("TALLYREQUEST", "Import Data")),
                new XElement("BODY",
                    new XElement("IMPORTDATA",
                        new XElement("REQUESTDESC",
                            new XElement("REPORTNAME", "Vouchers"),
                            new XElement("STATICVARIABLES",
                                new XElement("SVCURRENTCOMPANY", request.CompanyName.Trim()))),
                        requestData))));

        using var stream = new MemoryStream();
        var settings = new XmlWriterSettings
        {
            Encoding = Utf8NoBom,
            Indent = true,
            OmitXmlDeclaration = false
        };

        using (var writer = XmlWriter.Create(stream, settings))
        {
            doc.Save(writer);
        }

        return Utf8NoBom.GetString(stream.ToArray());
    }

    private static XElement BuildVoucherMessage(TallySalesVoucherExportItem voucher, TallyLedgerNames ledgers)
    {
        ArgumentNullException.ThrowIfNull(voucher);

        if (string.IsNullOrWhiteSpace(voucher.InvoiceNumber))
        {
            throw new ArgumentException("InvoiceNumber is required.", nameof(voucher));
        }

        if (string.IsNullOrWhiteSpace(voucher.PartyLedgerName))
        {
            throw new ArgumentException($"PartyLedgerName is required for invoice '{voucher.InvoiceNumber}'.", nameof(voucher));
        }

        var taxable = RoundMoney(voucher.TaxableAmount);
        var cgst = RoundMoney(voucher.CgstAmount);
        var sgst = RoundMoney(voucher.SgstAmount);
        var igst = RoundMoney(voucher.IgstAmount);
        var roundOff = RoundMoney(voucher.RoundOff);
        var grandTotal = RoundMoney(voucher.GrandTotal);

        if (taxable < 0m || cgst < 0m || sgst < 0m || igst < 0m || grandTotal <= 0m)
        {
            throw new InvalidOperationException(
                $"Invoice '{voucher.InvoiceNumber}' contains invalid negative or zero totals.");
        }

        if (voucher.IsInterState && (cgst != 0m || sgst != 0m))
        {
            throw new InvalidOperationException(
                $"Inter-state invoice '{voucher.InvoiceNumber}' cannot include CGST or SGST.");
        }

        if (!voucher.IsInterState && igst != 0m)
        {
            throw new InvalidOperationException(
                $"Intra-state invoice '{voucher.InvoiceNumber}' cannot include IGST.");
        }

        var expectedTotal = RoundMoney(taxable + cgst + sgst + igst + roundOff);
        if (expectedTotal != grandTotal)
        {
            throw new InvalidOperationException(
                $"Invoice '{voucher.InvoiceNumber}' is unbalanced (Computed: {expectedTotal:F2}, GrandTotal: {grandTotal:F2}).");
        }

        var voucherElement = new XElement("VOUCHER",
            new XAttribute("VCHTYPE", "Sales"),
            new XAttribute("ACTION", "Create"),
            new XElement("DATE", voucher.InvoiceDate.ToString("yyyyMMdd", CultureInfo.InvariantCulture)),
            new XElement("VOUCHERTYPENAME", "Sales"),
            new XElement("VOUCHERNUMBER", voucher.InvoiceNumber.Trim()),
            new XElement("PARTYLEDGERNAME", voucher.PartyLedgerName.Trim()));

        if (!string.IsNullOrWhiteSpace(voucher.PartyGstin))
        {
            voucherElement.Add(new XElement("PARTYGSTIN", voucher.PartyGstin.Trim().ToUpperInvariant()));
        }

        if (!string.IsNullOrWhiteSpace(voucher.Narration))
        {
            voucherElement.Add(new XElement("NARRATION", voucher.Narration.Trim()));
        }

        // TallyPrime XML sign convention: debits are negative (ISDEEMEDPOSITIVE=Yes), credits are positive (No).
        voucherElement.Add(CreateLedgerEntry(voucher.PartyLedgerName.Trim(), isDebit: true, amount: grandTotal));

        if (taxable > 0m)
        {
            voucherElement.Add(CreateLedgerEntry(ledgers.SalesLedger, isDebit: false, amount: taxable));
        }

        if (voucher.IsInterState)
        {
            if (igst > 0m)
            {
                voucherElement.Add(CreateLedgerEntry(ledgers.OutputIgstLedger, isDebit: false, amount: igst));
            }
        }
        else
        {
            if (cgst > 0m)
            {
                voucherElement.Add(CreateLedgerEntry(ledgers.OutputCgstLedger, isDebit: false, amount: cgst));
            }

            if (sgst > 0m)
            {
                voucherElement.Add(CreateLedgerEntry(ledgers.OutputSgstLedger, isDebit: false, amount: sgst));
            }
        }

        if (roundOff != 0m)
        {
            // Positive round-off adds to invoice total -> credit Round Off; negative round-off -> debit Round Off.
            voucherElement.Add(CreateLedgerEntry(
                ledgers.RoundOffLedger,
                isDebit: roundOff < 0m,
                amount: Math.Abs(roundOff)));
        }

        return new XElement("TALLYMESSAGE",
            new XAttribute(XNamespace.Xmlns + "UDF", "TallyUDF"),
            voucherElement);
    }

    private static XElement CreateLedgerEntry(string ledgerName, bool isDebit, decimal amount)
    {
        var signedAmount = isDebit ? -RoundMoney(amount) : RoundMoney(amount);
        return new XElement("ALLLEDGERENTRIES.LIST",
            new XElement("LEDGERNAME", ledgerName),
            new XElement("ISDEEMEDPOSITIVE", isDebit ? "Yes" : "No"),
            new XElement("AMOUNT", signedAmount.ToString("F2", CultureInfo.InvariantCulture)));
    }

    private static decimal RoundMoney(decimal value) =>
        Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
