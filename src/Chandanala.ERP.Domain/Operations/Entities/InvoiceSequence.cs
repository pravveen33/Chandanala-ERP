using Chandanala.ERP.Domain.Common.Base;

namespace Chandanala.ERP.Domain.Operations.Entities;

public sealed class InvoiceSequence : AuditableEntity
{
    public const string SalesPrefix = "SINV";
    public const string PurchasePrefix = "PINV";

    private InvoiceSequence()
    {
    }

    public string Prefix { get; private set; } = "INV";

    public string PeriodKey { get; private set; } = string.Empty;

    public int NextNumber { get; private set; } = 1;

    public static InvoiceSequence Create(string prefix, string periodKey, int startingNumber = 1)
    {
        if (string.IsNullOrWhiteSpace(prefix))
            throw new ArgumentException("Prefix is required.", nameof(prefix));

        if (string.IsNullOrWhiteSpace(periodKey))
            throw new ArgumentException("Period key is required.", nameof(periodKey));

        if (startingNumber < 1)
            throw new ArgumentOutOfRangeException(nameof(startingNumber), "Starting number must be at least 1.");

        return new InvoiceSequence
        {
            Prefix = prefix.Trim().ToUpperInvariant(),
            PeriodKey = periodKey.Trim(),
            NextNumber = startingNumber
        };
    }

    public string AllocateNext()
    {
        var formatted = FormatInvoiceNumber(Prefix, PeriodKey, NextNumber);
        NextNumber += 1;
        return formatted;
    }

    public static string FormatInvoiceNumber(string prefix, string periodKey, int sequenceNumber)
    {
        if (string.IsNullOrWhiteSpace(prefix))
            throw new ArgumentException("Prefix is required.", nameof(prefix));

        if (string.IsNullOrWhiteSpace(periodKey))
            throw new ArgumentException("Period key is required.", nameof(periodKey));

        if (sequenceNumber < 1)
            throw new ArgumentOutOfRangeException(nameof(sequenceNumber), "Sequence number must be at least 1.");

        return $"{prefix.Trim().ToUpperInvariant()}-{periodKey.Trim()}-{sequenceNumber:D4}";
    }

    /// <summary>
    /// Resolves the standard Indian GST fiscal year key (April 1 – March 31) in <c>YYYY/YY</c> format.
    /// Example: 2026-12-29 -> <c>2026/27</c>, 2027-03-31 -> <c>2026/27</c>, 2027-04-01 -> <c>2027/28</c>.
    /// </summary>
    public static string ResolveIndianFiscalYearKey(DateOnly date)
    {
        var startYear = date.Month >= 4 ? date.Year : date.Year - 1;
        var endYearShort = (startYear + 1) % 100;
        return $"{startYear}/{endYearShort:D2}";
    }

    /// <summary>
    /// Formats a Raintech-compatible fiscal-year invoice number: <c>{PREFIX}-{SEQUENCE:0000}-{YYYY/YY}</c>.
    /// Examples: <c>SINV-0001-2026/27</c>, <c>PINV-0237-2024/25</c>.
    /// </summary>
    public static string FormatFiscalYearInvoiceNumber(string prefix, string fiscalYearKey, int sequenceNumber)
    {
        if (string.IsNullOrWhiteSpace(prefix))
            throw new ArgumentException("Prefix is required.", nameof(prefix));

        if (string.IsNullOrWhiteSpace(fiscalYearKey))
            throw new ArgumentException("Fiscal year key is required.", nameof(fiscalYearKey));

        if (sequenceNumber < 1)
            throw new ArgumentOutOfRangeException(nameof(sequenceNumber), "Sequence number must be at least 1.");

        return $"{prefix.Trim().ToUpperInvariant()}-{sequenceNumber:D4}-{fiscalYearKey.Trim()}";
    }
}
