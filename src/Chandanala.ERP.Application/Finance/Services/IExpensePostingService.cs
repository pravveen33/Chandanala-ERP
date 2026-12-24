namespace Chandanala.ERP.Application.Finance.Services;

public sealed record ExpensePostingResult(
    Guid ExpenseEntryId,
    Guid JournalEntryId,
    string VoucherNumber,
    decimal TotalAmount);

public interface IExpensePostingService
{
    Task<ExpensePostingResult> PostApprovedExpenseAsync(Guid expenseEntryId, CancellationToken ct = default);
}
