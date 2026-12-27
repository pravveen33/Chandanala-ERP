using Chandanala.ERP.Domain.Common.Base;

namespace Chandanala.ERP.Domain.Operations.Entities;

public sealed class InvoiceSequence : AuditableEntity
{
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
}
