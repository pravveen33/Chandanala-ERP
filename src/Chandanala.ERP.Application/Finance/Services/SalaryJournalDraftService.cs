using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Domain.Finance.Entities;
using Chandanala.ERP.Domain.Finance.Enums;
using Chandanala.ERP.Domain.Operations.Entities;
using Microsoft.EntityFrameworkCore;

namespace Chandanala.ERP.Application.Finance.Services;

public sealed record SalaryJournalDraftResult(
    bool AlreadyExists,
    Guid JournalEntryId,
    string VoucherNumber,
    decimal TotalDebit,
    decimal TotalCredit);

public interface ISalaryJournalDraftService
{
    Task<SalaryJournalDraftResult> CreateDraftAsync(SalaryRun run, CancellationToken ct = default);
}

/// <summary>
/// Deterministic, draft-only builder converting an Approved/Paid <see cref="SalaryRun"/>
/// into a balanced double-entry <see cref="JournalEntry"/> in <see cref="JournalEntryStatus.Draft"/>.
/// Never auto-posts to the General Ledger.
/// </summary>
public sealed class SalaryJournalDraftService : ISalaryJournalDraftService
{
    public const string SourceModuleName = "Payroll";
    public const string SalaryExpenseAccountCode = "6410";
    public const string SalaryPayableAccountCode = "2150";
    public const string DeductionsPayableAccountCode = "2110";
    public const int MaxVoucherNumberLength = 60;

    private readonly IFinanceDbContext _financeDb;
    private readonly TimeProvider _timeProvider;

    public SalaryJournalDraftService(IFinanceDbContext financeDb, TimeProvider timeProvider)
    {
        _financeDb = financeDb ?? throw new ArgumentNullException(nameof(financeDb));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public static string BuildReferenceKey(SalaryRun run)
    {
        ArgumentNullException.ThrowIfNull(run);

        var key = $"PAYROLL-{run.RunNumber.Trim().ToUpperInvariant()}-{run.PeriodYear}{run.PeriodMonth:D2}";
        return key.Length <= MaxVoucherNumberLength
            ? key
            : key[..MaxVoucherNumberLength];
    }

    public static JournalEntry BuildDraftJournalEntry(
        SalaryRun run,
        Guid financialPeriodId,
        DateOnly entryDate,
        IReadOnlyDictionary<string, ChartOfAccount> accountsByCode)
    {
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(accountsByCode);

        if (run.Status is not (SalaryRunStatus.Approved or SalaryRunStatus.Paid))
        {
            throw new InvalidOperationException(
                $"Salary run '{run.RunNumber}' must be Approved or Paid before creating a draft journal entry (current status: {run.Status}).");
        }

        var gross = decimal.Round(run.TotalGrossAmount, 2, MidpointRounding.AwayFromZero);
        var net = decimal.Round(run.TotalNetAmount, 2, MidpointRounding.AwayFromZero);

        if (gross <= 0m || net <= 0m)
        {
            throw new InvalidOperationException(
                $"Salary run '{run.RunNumber}' must have positive gross and net amounts before creating a draft journal entry.");
        }

        var deductions = decimal.Round(gross - net, 2, MidpointRounding.AwayFromZero);
        if (deductions < 0m)
        {
            throw new InvalidOperationException(
                $"Salary run '{run.RunNumber}' net amount ({net:N2}) cannot exceed gross amount ({gross:N2}).");
        }

        var salaryExpense = RequireAccount(accountsByCode, SalaryExpenseAccountCode);
        var salaryPayable = RequireAccount(accountsByCode, SalaryPayableAccountCode);

        var voucherNumber = BuildReferenceKey(run);
        var narration = $"Draft payroll accrual for {run.RunNumber} ({run.PeriodYear}-{run.PeriodMonth:D2})";

        var entry = JournalEntry.Create(
            voucherNumber: voucherNumber,
            entryDate: entryDate,
            financialPeriodId: financialPeriodId,
            sourceModule: SourceModuleName,
            narration: narration,
            sourceEntityId: run.Id);

        entry.AddLine(
            accountId: salaryExpense.Id,
            debitAmount: gross,
            creditAmount: 0m,
            description: $"Gross salary expense ({run.RunNumber})");

        entry.AddLine(
            accountId: salaryPayable.Id,
            debitAmount: 0m,
            creditAmount: net,
            description: $"Net salary payable ({run.RunNumber})");

        if (deductions > 0m)
        {
            var deductionsPayable = RequireAccount(accountsByCode, DeductionsPayableAccountCode);
            entry.AddLine(
                accountId: deductionsPayable.Id,
                debitAmount: 0m,
                creditAmount: deductions,
                description: $"Payroll deductions payable ({run.RunNumber})");
        }

        return entry;
    }

    public async Task<SalaryJournalDraftResult> CreateDraftAsync(SalaryRun run, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(run);

        if (run.Status is not (SalaryRunStatus.Approved or SalaryRunStatus.Paid))
        {
            throw new InvalidOperationException(
                $"Salary run '{run.RunNumber}' must be Approved or Paid before creating a draft journal entry (current status: {run.Status}).");
        }

        var voucherNumber = BuildReferenceKey(run);
        var existing = await _financeDb.JournalEntries
            .AsNoTracking()
            .FirstOrDefaultAsync(j => j.VoucherNumber == voucherNumber, ct);

        if (existing is not null)
        {
            var existingLines = await _financeDb.JournalEntryLines
                .AsNoTracking()
                .Where(l => l.JournalEntryId == existing.Id)
                .ToListAsync(ct);

            return new SalaryJournalDraftResult(
                AlreadyExists: true,
                JournalEntryId: existing.Id,
                VoucherNumber: existing.VoucherNumber,
                TotalDebit: existingLines.Sum(l => l.DebitAmount),
                TotalCredit: existingLines.Sum(l => l.CreditAmount));
        }

        var entryDate = new DateOnly(
            run.PeriodYear,
            run.PeriodMonth,
            DateTime.DaysInMonth(run.PeriodYear, run.PeriodMonth));

        var period = await _financeDb.FinancialPeriods
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.StartDate <= entryDate && p.EndDate >= entryDate, ct)
            ?? await _financeDb.FinancialPeriods
                .AsNoTracking()
                .OrderByDescending(p => p.StartDate)
                .FirstOrDefaultAsync(p => !p.IsClosed, ct)
            ?? throw new InvalidOperationException(
                $"No open financial period found for payroll date {entryDate:yyyy-MM-dd}.");

        if (period.IsClosed)
        {
            throw new InvalidOperationException(
                $"Financial period '{period.Code}' is closed and cannot accept payroll draft journals.");
        }

        var accounts = await _financeDb.ChartOfAccounts
            .AsNoTracking()
            .Where(a => a.IsActive)
            .ToListAsync(ct);

        var accountsByCode = accounts.ToDictionary(a => a.Code, StringComparer.OrdinalIgnoreCase);
        var entry = BuildDraftJournalEntry(run, period.Id, entryDate, accountsByCode);

        _financeDb.JournalEntries.Add(entry);
        _financeDb.JournalEntryLines.AddRange(entry.Lines);
        await _financeDb.SaveChangesAsync(ct);

        return new SalaryJournalDraftResult(
            AlreadyExists: false,
            JournalEntryId: entry.Id,
            VoucherNumber: entry.VoucherNumber,
            TotalDebit: entry.Lines.Sum(l => l.DebitAmount),
            TotalCredit: entry.Lines.Sum(l => l.CreditAmount));
    }

    private static ChartOfAccount RequireAccount(
        IReadOnlyDictionary<string, ChartOfAccount> accountsByCode,
        string code)
    {
        if (!accountsByCode.TryGetValue(code, out var account))
        {
            throw new InvalidOperationException(
                $"Required Chart of Accounts code '{code}' is missing or inactive.");
        }

        return account;
    }
}
