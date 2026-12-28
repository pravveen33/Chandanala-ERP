using Chandanala.ERP.Domain.Common.Base;

namespace Chandanala.ERP.Domain.Medicines.Entities;

public sealed class ProductCodeSequence : AuditableEntity
{
    public const string DefaultPrefix = "MED";

    private ProductCodeSequence()
    {
    }

    public string Prefix { get; private set; } = DefaultPrefix;

    public int NextNumber { get; private set; } = 1;

    public static ProductCodeSequence Create(string prefix = DefaultPrefix, int startingNumber = 1)
    {
        if (string.IsNullOrWhiteSpace(prefix))
            throw new ArgumentException("Prefix is required.", nameof(prefix));

        if (startingNumber < 1)
            throw new ArgumentOutOfRangeException(nameof(startingNumber), "Starting number must be at least 1.");

        return new ProductCodeSequence
        {
            Prefix = prefix.Trim().ToUpperInvariant(),
            NextNumber = startingNumber
        };
    }

    public string AllocateNext()
    {
        var formatted = FormatProductCode(Prefix, NextNumber);
        NextNumber += 1;
        return formatted;
    }

    public static string FormatProductCode(string prefix, int sequenceNumber)
    {
        if (string.IsNullOrWhiteSpace(prefix))
            throw new ArgumentException("Prefix is required.", nameof(prefix));

        if (sequenceNumber < 1)
            throw new ArgumentOutOfRangeException(nameof(sequenceNumber), "Sequence number must be at least 1.");

        return $"{prefix.Trim().ToUpperInvariant()}-{sequenceNumber:D6}";
    }
}
