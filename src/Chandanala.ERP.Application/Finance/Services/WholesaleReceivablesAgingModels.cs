namespace Chandanala.ERP.Application.Finance.Services;

public sealed record WholesaleReceivablesAgingRowDto(
    Guid CustomerId,
    string CustomerCode,
    string CustomerName,
    decimal CreditLimit,
    int PaymentTermsDays,
    int OpenInvoiceCount,
    decimal TotalReceivable,
    decimal BucketCurrent,
    decimal Bucket0To30,
    decimal Bucket31To60,
    decimal Bucket61To90,
    decimal Bucket90Plus,
    DateOnly? OldestDueDate,
    int MaxDaysOverdue,
    bool? IsOnHold = null,
    bool? IsCreditBlocked = null);

public static class WholesaleReceivablesAgingProjector
{
    /// <summary>
    /// Enforces server-side Admin redaction before rows are serialized or passed to UI components.
    /// Non-Admin callers always receive <see langword="null"/> for <c>IsOnHold</c> and <c>IsCreditBlocked</c>.
    /// </summary>
    public static IReadOnlyList<WholesaleReceivablesAgingRowDto> ApplyRoleRedaction(
        IEnumerable<WholesaleReceivablesAgingRowDto>? rows,
        bool isAdmin)
    {
        if (rows is null)
        {
            return [];
        }

        return rows
            .Select(row => isAdmin
                ? row
                : row with
                {
                    IsOnHold = null,
                    IsCreditBlocked = null
                })
            .ToList();
    }
}

public interface IWholesaleReceivablesAgingQueryService
{
    Task<IReadOnlyList<WholesaleReceivablesAgingRowDto>> GetAgingAsync(
        Guid tenantId,
        bool isAdmin,
        CancellationToken ct = default);
}
