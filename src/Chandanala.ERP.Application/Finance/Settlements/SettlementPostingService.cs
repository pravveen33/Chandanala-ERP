using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Domain.Finance.Entities;
using Chandanala.ERP.Domain.Finance.Enums;
using Microsoft.EntityFrameworkCore;

namespace Chandanala.ERP.Application.Finance.Settlements;

public sealed class SettlementPostingService : ISettlementPostingService
{
    public const string AccountsReceivableCode = "1200";
    public const string AccountsPayableCode = "2100";
    public const string DefaultCashAccountCode = "1010";
    public const string DefaultBankAccountCode = "1020";

    private readonly IFinanceDbContext _financeDb;
    private readonly TimeProvider _timeProvider;

    public SettlementPostingService(IFinanceDbContext financeDb, TimeProvider timeProvider)
    {
        _financeDb = financeDb ?? throw new ArgumentNullException(nameof(financeDb));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task<SettleVoucherResult> SettlePaymentVoucherAsync(
        SettlePaymentVoucherRequest request,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.VoucherId == Guid.Empty)
            throw new ArgumentException("VoucherId is required.", nameof(request));

        if (string.IsNullOrWhiteSpace(request.SettledBy))
            throw new ArgumentException("SettledBy is required.", nameof(request));

        var voucher = await _financeDb.PaymentVouchers
            .FirstOrDefaultAsync(v => v.Id == request.VoucherId, ct)
            ?? throw new InvalidOperationException($"Payment voucher '{request.VoucherId}' was not found.");

        EnsureApprovedAndSeparated(voucher.Status, voucher.ApprovedBy, request.SettledBy, voucher.VoucherNumber);

        var period = await ResolveOpenPeriodAsync(voucher.PaymentDate, ct);
        var accountsByCode = await LoadActiveAccountsByCodeAsync(ct);

        var apAccount = ResolveActiveAccount(accountsByCode, AccountsPayableCode, "Accounts Payable");
        var cashOrBankCode = ResolveCashOrBankAccountCode(voucher.PaymentMode, request.CashOrBankAccountCode);
        var cashOrBankAccount = ResolveActiveAccount(accountsByCode, cashOrBankCode, "Cash/Bank");

        var narration = string.IsNullOrWhiteSpace(request.Narration)
            ? $"Payment settlement {voucher.VoucherNumber}"
            : request.Narration.Trim();

        var journalEntry = JournalEntry.Create(
            voucherNumber: $"JE-{voucher.VoucherNumber}",
            entryDate: voucher.PaymentDate,
            financialPeriodId: period.Id,
            sourceModule: "FinanceSettlements",
            narration: narration,
            sourceEntityId: voucher.Id);

        journalEntry.AddLine(
            apAccount.Id,
            debitAmount: voucher.TotalAmount,
            creditAmount: 0m,
            partyType: PartyType.Supplier,
            partyId: voucher.SupplierId,
            description: $"Settlement {voucher.VoucherNumber}");

        journalEntry.AddLine(
            cashOrBankAccount.Id,
            debitAmount: 0m,
            creditAmount: voucher.TotalAmount,
            description: $"Settlement {voucher.VoucherNumber}");

        journalEntry.Post(_timeProvider, request.SettledBy, period);

        _financeDb.JournalEntries.Add(journalEntry);
        _financeDb.JournalEntryLines.AddRange(journalEntry.Lines);
        voucher.MarkSettled(request.SettledBy, journalEntry.Id, request.SettledAtUtc);

        await _financeDb.SaveChangesAsync(ct);

        return new SettleVoucherResult(
            voucher.Id,
            voucher.VoucherNumber,
            journalEntry.Id,
            voucher.TotalAmount,
            voucher.Status,
            voucher.SettledAtUtc!.Value);
    }

    public async Task<SettleVoucherResult> SettleReceiptVoucherAsync(
        SettleReceiptVoucherRequest request,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.VoucherId == Guid.Empty)
            throw new ArgumentException("VoucherId is required.", nameof(request));

        if (string.IsNullOrWhiteSpace(request.SettledBy))
            throw new ArgumentException("SettledBy is required.", nameof(request));

        var voucher = await _financeDb.ReceiptVouchers
            .FirstOrDefaultAsync(v => v.Id == request.VoucherId, ct)
            ?? throw new InvalidOperationException($"Receipt voucher '{request.VoucherId}' was not found.");

        EnsureApprovedAndSeparated(voucher.Status, voucher.ApprovedBy, request.SettledBy, voucher.VoucherNumber);

        var period = await ResolveOpenPeriodAsync(voucher.ReceiptDate, ct);
        var accountsByCode = await LoadActiveAccountsByCodeAsync(ct);

        var arAccount = ResolveActiveAccount(accountsByCode, AccountsReceivableCode, "Accounts Receivable");
        var cashOrBankCode = ResolveCashOrBankAccountCode(voucher.PaymentMode, request.CashOrBankAccountCode);
        var cashOrBankAccount = ResolveActiveAccount(accountsByCode, cashOrBankCode, "Cash/Bank");

        var narration = string.IsNullOrWhiteSpace(request.Narration)
            ? $"Receipt settlement {voucher.VoucherNumber}"
            : request.Narration.Trim();

        var journalEntry = JournalEntry.Create(
            voucherNumber: $"JE-{voucher.VoucherNumber}",
            entryDate: voucher.ReceiptDate,
            financialPeriodId: period.Id,
            sourceModule: "FinanceSettlements",
            narration: narration,
            sourceEntityId: voucher.Id);

        journalEntry.AddLine(
            cashOrBankAccount.Id,
            debitAmount: voucher.TotalAmount,
            creditAmount: 0m,
            description: $"Collection {voucher.VoucherNumber}");

        journalEntry.AddLine(
            arAccount.Id,
            debitAmount: 0m,
            creditAmount: voucher.TotalAmount,
            partyType: PartyType.Customer,
            partyId: voucher.CustomerId,
            description: $"Collection {voucher.VoucherNumber}");

        journalEntry.Post(_timeProvider, request.SettledBy, period);

        _financeDb.JournalEntries.Add(journalEntry);
        _financeDb.JournalEntryLines.AddRange(journalEntry.Lines);
        voucher.MarkSettled(request.SettledBy, journalEntry.Id, request.SettledAtUtc);

        await _financeDb.SaveChangesAsync(ct);

        return new SettleVoucherResult(
            voucher.Id,
            voucher.VoucherNumber,
            journalEntry.Id,
            voucher.TotalAmount,
            voucher.Status,
            voucher.SettledAtUtc!.Value);
    }

    private static void EnsureApprovedAndSeparated(
        VoucherSettlementStatus status,
        string? approvedBy,
        string settledBy,
        string voucherNumber)
    {
        if (status != VoucherSettlementStatus.Approved)
        {
            throw new InvalidOperationException(
                $"Voucher '{voucherNumber}' must be Approved before settlement (current status: {status}).");
        }

        if (!string.IsNullOrWhiteSpace(approvedBy)
            && string.Equals(approvedBy.Trim(), settledBy.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"Separation of duties violation: '{settledBy.Trim()}' cannot both approve and settle voucher '{voucherNumber}'.");
        }
    }

    private async Task<FinancialPeriod> ResolveOpenPeriodAsync(DateOnly date, CancellationToken ct)
    {
        var period = await _financeDb.FinancialPeriods
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.StartDate <= date && p.EndDate >= date, ct)
            ?? throw new InvalidOperationException($"No financial period covers settlement date {date:yyyy-MM-dd}.");

        if (period.IsClosed)
            throw new InvalidOperationException($"Financial period '{period.Code}' is closed and cannot accept postings.");

        return period;
    }

    private async Task<Dictionary<string, ChartOfAccount>> LoadActiveAccountsByCodeAsync(CancellationToken ct)
    {
        var accounts = await _financeDb.ChartOfAccounts
            .AsNoTracking()
            .Where(a => a.IsActive)
            .ToListAsync(ct);

        return accounts.ToDictionary(a => a.Code, StringComparer.OrdinalIgnoreCase);
    }

    private static ChartOfAccount ResolveActiveAccount(
        IReadOnlyDictionary<string, ChartOfAccount> accountsByCode,
        string code,
        string label)
    {
        if (!accountsByCode.TryGetValue(code, out var account))
            throw new InvalidOperationException($"Required active GL account '{code}' ({label}) was not found.");

        return account;
    }

    private static string ResolveCashOrBankAccountCode(PaymentMode paymentMode, string? overrideCode)
    {
        if (!string.IsNullOrWhiteSpace(overrideCode))
            return overrideCode.Trim();

        return paymentMode == PaymentMode.Cash
            ? DefaultCashAccountCode
            : DefaultBankAccountCode;
    }
}
