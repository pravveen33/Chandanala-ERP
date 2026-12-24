using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Domain.Finance.Entities;
using Chandanala.ERP.Domain.Finance.Enums;
using Microsoft.EntityFrameworkCore;

namespace Chandanala.ERP.Application.Finance.Services;

public sealed class ExpensePostingService : IExpensePostingService
{
    private const string InputCgstCode = "1301";
    private const string InputSgstCode = "1302";
    private const string InputIgstCode = "1303";
    private const string ExpensesPayableCode = "2110";

    private readonly IFinanceDbContext _financeDb;
    private readonly TimeProvider _timeProvider;

    public ExpensePostingService(IFinanceDbContext financeDb, TimeProvider timeProvider)
    {
        _financeDb = financeDb ?? throw new ArgumentNullException(nameof(financeDb));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task<ExpensePostingResult> PostApprovedExpenseAsync(Guid expenseEntryId, CancellationToken ct = default)
    {
        var expense = await _financeDb.ExpenseEntries
            .FirstOrDefaultAsync(e => e.Id == expenseEntryId, ct)
            ?? throw new InvalidOperationException($"Expense entry '{expenseEntryId}' was not found.");

        if (expense.JournalEntryId is not null)
        {
            throw new InvalidOperationException($"Expense entry '{expense.ExpenseNumber}' is already posted.");
        }

        if (expense.Status != ExpenseStatus.Approved
            || string.IsNullOrWhiteSpace(expense.ApprovedBy)
            || expense.ApprovedAt is null)
        {
            throw new InvalidOperationException(
                $"Expense entry '{expense.ExpenseNumber}' must be approved before posting (No Approval = No Execution).");
        }

        var period = await _financeDb.FinancialPeriods
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.StartDate <= expense.ExpenseDate && p.EndDate >= expense.ExpenseDate, ct)
            ?? throw new InvalidOperationException(
                $"No financial period covers expense date {expense.ExpenseDate:yyyy-MM-dd}.");

        if (period.IsClosed)
        {
            throw new InvalidOperationException(
                $"Financial period '{period.Code}' is closed and cannot accept postings.");
        }

        var accounts = await _financeDb.ChartOfAccounts
            .AsNoTracking()
            .Where(a => a.IsActive)
            .ToListAsync(ct);

        var accountsById = accounts.ToDictionary(a => a.Id);
        var accountsByCode = accounts.ToDictionary(a => a.Code, StringComparer.OrdinalIgnoreCase);

        if (!accountsById.ContainsKey(expense.ExpenseAccountId))
        {
            throw new InvalidOperationException("Expense account does not exist or is inactive.");
        }

        var voucherNumber = await AllocateVoucherNumberAsync(expense.ExpenseDate, ct);

        var journalEntry = JournalEntry.Create(
            voucherNumber: voucherNumber,
            entryDate: expense.ExpenseDate,
            financialPeriodId: period.Id,
            sourceModule: "StoreExpenses",
            narration: $"{expense.ExpenseNumber}: {expense.Description} (Paid to {expense.PaidTo})",
            sourceEntityId: expense.Id);

        AddDebitLines(journalEntry, expense, accountsByCode);
        AddCreditLines(journalEntry, expense, accountsById, accountsByCode);

        var totalDebits = journalEntry.Lines.Sum(l => l.DebitAmount);
        var totalCredits = journalEntry.Lines.Sum(l => l.CreditAmount);

        if (totalDebits != totalCredits || totalDebits != expense.TotalAmount)
        {
            throw new InvalidOperationException(
                $"Journal entry balance mismatch (Debits: {totalDebits:N2}, Credits: {totalCredits:N2}, Expense Total: {expense.TotalAmount:N2}).");
        }

        journalEntry.Post(_timeProvider, expense.ApprovedBy, period);

        _financeDb.JournalEntries.Add(journalEntry);
        _financeDb.JournalEntryLines.AddRange(journalEntry.Lines);
        expense.MarkPosted(journalEntry.Id);

        await _financeDb.SaveChangesAsync(ct);

        return new ExpensePostingResult(
            expense.Id,
            journalEntry.Id,
            voucherNumber,
            expense.TotalAmount);
    }

    private static void AddDebitLines(
        JournalEntry journalEntry,
        ExpenseEntry expense,
        IReadOnlyDictionary<string, ChartOfAccount> accountsByCode)
    {
        if (expense.GstTreatment == GstTreatment.EligibleItc)
        {
            if (expense.TaxableAmount > 0m)
            {
                journalEntry.AddLine(
                    expense.ExpenseAccountId,
                    debitAmount: expense.TaxableAmount,
                    creditAmount: 0m,
                    description: expense.Description);
            }

            if (expense.CgstAmount > 0m)
            {
                var cgstAccount = ResolveActiveAccountByCode(accountsByCode, InputCgstCode, "Input CGST");
                journalEntry.AddLine(
                    cgstAccount.Id,
                    debitAmount: expense.CgstAmount,
                    creditAmount: 0m,
                    description: "Input CGST");
            }

            if (expense.SgstAmount > 0m)
            {
                var sgstAccount = ResolveActiveAccountByCode(accountsByCode, InputSgstCode, "Input SGST");
                journalEntry.AddLine(
                    sgstAccount.Id,
                    debitAmount: expense.SgstAmount,
                    creditAmount: 0m,
                    description: "Input SGST");
            }

            if (expense.IgstAmount > 0m)
            {
                var igstAccount = ResolveActiveAccountByCode(accountsByCode, InputIgstCode, "Input IGST");
                journalEntry.AddLine(
                    igstAccount.Id,
                    debitAmount: expense.IgstAmount,
                    creditAmount: 0m,
                    description: "Input IGST");
            }
        }
        else
        {
            journalEntry.AddLine(
                expense.ExpenseAccountId,
                debitAmount: expense.TotalAmount,
                creditAmount: 0m,
                description: expense.Description);
        }
    }

    private static void AddCreditLines(
        JournalEntry journalEntry,
        ExpenseEntry expense,
        IReadOnlyDictionary<Guid, ChartOfAccount> accountsById,
        IReadOnlyDictionary<string, ChartOfAccount> accountsByCode)
    {
        if (expense.AmountPaid < 0m || expense.AmountPaid > expense.TotalAmount)
        {
            throw new InvalidOperationException("AmountPaid is outside valid bounds.");
        }

        if (expense.AmountPaid == expense.TotalAmount)
        {
            var paymentAccount = ResolvePaymentAccount(expense.PaymentAccountId, accountsById);
            journalEntry.AddLine(
                paymentAccount.Id,
                debitAmount: 0m,
                creditAmount: expense.TotalAmount,
                description: $"Paid via {expense.PaymentMode}");
            return;
        }

        if (expense.AmountPaid == 0m)
        {
            var creditAccount = expense.PaymentAccountId.HasValue
                ? ResolvePaymentAccount(expense.PaymentAccountId, accountsById)
                : ResolveActiveAccountByCode(accountsByCode, ExpensesPayableCode, "Expenses Payable");

            journalEntry.AddLine(
                creditAccount.Id,
                debitAmount: 0m,
                creditAmount: expense.TotalAmount,
                description: "Expense payable");
            return;
        }

        var paidAccount = ResolvePaymentAccount(expense.PaymentAccountId, accountsById);
        var payableAccount = ResolveActiveAccountByCode(accountsByCode, ExpensesPayableCode, "Expenses Payable");
        var balancePayable = expense.TotalAmount - expense.AmountPaid;

        journalEntry.AddLine(
            paidAccount.Id,
            debitAmount: 0m,
            creditAmount: expense.AmountPaid,
            description: $"Partial payment via {expense.PaymentMode}");

        journalEntry.AddLine(
            payableAccount.Id,
            debitAmount: 0m,
            creditAmount: balancePayable,
            description: "Balance payable");
    }

    private static ChartOfAccount ResolvePaymentAccount(
        Guid? paymentAccountId,
        IReadOnlyDictionary<Guid, ChartOfAccount> accountsById)
    {
        if (!paymentAccountId.HasValue || !accountsById.TryGetValue(paymentAccountId.Value, out var account))
        {
            throw new InvalidOperationException("PaymentAccountId is required and must refer to an active account.");
        }

        return account;
    }

    private static ChartOfAccount ResolveActiveAccountByCode(
        IReadOnlyDictionary<string, ChartOfAccount> accountsByCode,
        string code,
        string label)
    {
        if (!accountsByCode.TryGetValue(code, out var account))
        {
            throw new InvalidOperationException($"Required active account '{code}' ({label}) was not found.");
        }

        return account;
    }

    private async Task<string> AllocateVoucherNumberAsync(DateOnly expenseDate, CancellationToken ct)
    {
        var fyStartYear = expenseDate.Month >= 4 ? expenseDate.Year : expenseDate.Year - 1;
        var fyCode = $"{fyStartYear % 100:D2}{(fyStartYear + 1) % 100:D2}";

        var sequence = await _financeDb.VoucherSequences
            .FirstOrDefaultAsync(v => v.VoucherType == VoucherType.JV && v.FiscalCode == fyCode, ct);

        if (sequence is not null)
        {
            return sequence.AllocateNext();
        }

        var prefix = $"JV-{fyCode}-";
        var existingVouchers = await _financeDb.JournalEntries
            .AsNoTracking()
            .Where(j => j.VoucherNumber.StartsWith(prefix))
            .Select(j => j.VoucherNumber)
            .ToListAsync(ct);

        var maxSeq = 0;
        foreach (var voucher in existingVouchers)
        {
            if (voucher.Length > prefix.Length && int.TryParse(voucher[prefix.Length..], out var seq) && seq > maxSeq)
            {
                maxSeq = seq;
            }
        }

        return $"{prefix}{(maxSeq + 1):D4}";
    }
}
