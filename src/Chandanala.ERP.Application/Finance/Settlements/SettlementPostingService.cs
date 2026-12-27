using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Application.Abstractions.Security;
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
    private readonly ICurrentUserService _currentUser;
    private readonly TimeProvider _timeProvider;

    public SettlementPostingService(
        IFinanceDbContext financeDb,
        ICurrentUserService currentUser,
        TimeProvider timeProvider)
    {
        _financeDb = financeDb ?? throw new ArgumentNullException(nameof(financeDb));
        _currentUser = currentUser ?? throw new ArgumentNullException(nameof(currentUser));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task<SettleVoucherResult> SettlePaymentVoucherAsync(
        SettlePaymentVoucherRequest request,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.VoucherId == Guid.Empty)
            throw new ArgumentException("VoucherId is required.", nameof(request));

        var actor = RequireAuthenticatedActor();

        var voucher = await _financeDb.PaymentVouchers
            .FirstOrDefaultAsync(v => v.Id == request.VoucherId, ct)
            ?? throw new InvalidOperationException($"Payment voucher '{request.VoucherId}' was not found.");

        EnsureApprovedAndSeparated(voucher.Status, voucher.ApprovedBy, actor, voucher.VoucherNumber);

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

        journalEntry.Post(_timeProvider, actor, period);

        _financeDb.JournalEntries.Add(journalEntry);
        _financeDb.JournalEntryLines.AddRange(journalEntry.Lines);
        voucher.MarkSettled(actor, journalEntry.Id, request.SettledAtUtc);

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

        var actor = RequireAuthenticatedActor();

        var voucher = await _financeDb.ReceiptVouchers
            .FirstOrDefaultAsync(v => v.Id == request.VoucherId, ct)
            ?? throw new InvalidOperationException($"Receipt voucher '{request.VoucherId}' was not found.");

        EnsureApprovedAndSeparated(voucher.Status, voucher.ApprovedBy, actor, voucher.VoucherNumber);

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

        journalEntry.Post(_timeProvider, actor, period);

        _financeDb.JournalEntries.Add(journalEntry);
        _financeDb.JournalEntryLines.AddRange(journalEntry.Lines);
        voucher.MarkSettled(actor, journalEntry.Id, request.SettledAtUtc);

        await _financeDb.SaveChangesAsync(ct);

        return new SettleVoucherResult(
            voucher.Id,
            voucher.VoucherNumber,
            journalEntry.Id,
            voucher.TotalAmount,
            voucher.Status,
            voucher.SettledAtUtc!.Value);
    }

    private string RequireAuthenticatedActor()
    {
        if (!_currentUser.IsAuthenticated)
            throw new UnauthorizedAccessException("An authenticated user is required to settle vouchers.");

        var actor = !string.IsNullOrWhiteSpace(_currentUser.UserName)
            ? _currentUser.UserName.Trim()
            : _currentUser.UserId?.Trim();

        if (string.IsNullOrWhiteSpace(actor))
            throw new UnauthorizedAccessException("Authenticated user identity is missing.");

        return actor;
    }

    private void EnsureApprovedAndSeparated(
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

        if (!string.IsNullOrWhiteSpace(approvedBy))
        {
            var approver = approvedBy.Trim();
            var matchesUserName = !string.IsNullOrWhiteSpace(_currentUser.UserName)
                && string.Equals(approver, _currentUser.UserName.Trim(), StringComparison.OrdinalIgnoreCase);
            var matchesUserId = !string.IsNullOrWhiteSpace(_currentUser.UserId)
                && string.Equals(approver, _currentUser.UserId.Trim(), StringComparison.OrdinalIgnoreCase);

            if (matchesUserName || matchesUserId || string.Equals(approver, settledBy.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"Separation of duties violation: '{settledBy.Trim()}' cannot both approve and settle voucher '{voucherNumber}'.");
            }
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
