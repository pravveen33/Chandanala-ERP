using Chandanala.ERP.Domain.Common.Base;

namespace Chandanala.ERP.Domain.Finance.Entities;

public sealed class FinancialPeriod : AuditableEntity
{
    private FinancialPeriod()
    {
    }

    public string Code { get; private set; } = string.Empty;

    public DateOnly StartDate { get; private set; }

    public DateOnly EndDate { get; private set; }

    public bool IsClosed { get; private set; }

    public DateTimeOffset? ClosedAt { get; private set; }

    public string? ClosedBy { get; private set; }

    public static FinancialPeriod Create(
        string code,
        DateOnly startDate,
        DateOnly endDate)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Period code is required.", nameof(code));

        if (endDate < startDate)
            throw new ArgumentException("EndDate cannot be earlier than StartDate.", nameof(endDate));

        return new FinancialPeriod
        {
            Code = code.Trim(),
            StartDate = startDate,
            EndDate = endDate,
            IsClosed = false
        };
    }

    public bool ContainsDate(DateOnly date) => date >= StartDate && date <= EndDate;

    public void Close(TimeProvider timeProvider, string closedBy)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);

        if (string.IsNullOrWhiteSpace(closedBy))
            throw new ArgumentException("ClosedBy is required.", nameof(closedBy));

        if (IsClosed)
            throw new InvalidOperationException($"Financial period '{Code}' is already closed.");

        IsClosed = true;
        ClosedAt = timeProvider.GetUtcNow();
        ClosedBy = closedBy.Trim();
    }
}
