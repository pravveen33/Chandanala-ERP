using Chandanala.ERP.Domain.Common.Base;
using Chandanala.ERP.Domain.Finance.Enums;

namespace Chandanala.ERP.Domain.Finance.Entities;

public sealed class VoucherSequence : AuditableEntity
{
    private VoucherSequence()
    {
    }

    public VoucherType VoucherType { get; private set; }

    public string Prefix { get; private set; } = string.Empty;

    public string FiscalCode { get; private set; } = string.Empty;

    public int NextNumber { get; private set; } = 1;

    public static VoucherSequence Create(
        VoucherType voucherType,
        string prefix,
        string fiscalCode,
        int startingNumber = 1)
    {
        if (string.IsNullOrWhiteSpace(prefix))
            throw new ArgumentException("Prefix is required.", nameof(prefix));

        if (string.IsNullOrWhiteSpace(fiscalCode))
            throw new ArgumentException("Fiscal code is required.", nameof(fiscalCode));

        if (startingNumber < 1)
            throw new ArgumentOutOfRangeException(nameof(startingNumber), "Starting number must be at least 1.");

        return new VoucherSequence
        {
            VoucherType = voucherType,
            Prefix = prefix.Trim(),
            FiscalCode = fiscalCode.Trim(),
            NextNumber = startingNumber
        };
    }

    public string AllocateNext()
    {
        var formatted = $"{Prefix}-{FiscalCode}-{NextNumber:D4}";
        NextNumber += 1;
        return formatted;
    }
}
