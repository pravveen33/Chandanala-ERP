using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Domain.Finance.Entities;
using Chandanala.ERP.Domain.Finance.Enums;
using Microsoft.EntityFrameworkCore;

namespace Chandanala.ERP.Application.Finance.Services;

public sealed class PurchasePostingService : IPurchasePostingService
{
    public const string SourceModuleName = "Purchases";
    public const string CashAccountCode = "1010";
    public const string BankAccountCode = "1020";
    public const string InputCgstCode = "1301";
    public const string InputSgstCode = "1302";
    public const string InputIgstCode = "1303";
    public const string AccountsPayableCode = "2100";
    public const string MedicinePurchasesCode = "5010";
    public const string RoundOffAccountCode = "6560";

    private readonly IFinanceDbContext _financeDb;
    private readonly TimeProvider _timeProvider;

    public PurchasePostingService(IFinanceDbContext financeDb, TimeProvider timeProvider)
    {
        _financeDb = financeDb ?? throw new ArgumentNullException(nameof(financeDb));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task<PurchasePostingResult> PostCompletedPurchaseAsync(
        PostCompletedPurchaseRequest request,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.PurchaseId == Guid.Empty)
            throw new ArgumentException("PurchaseId is required.", nameof(request));

        if (string.IsNullOrWhiteSpace(request.InvoiceNumber))
            throw new ArgumentException("InvoiceNumber is required.", nameof(request));

        if (string.IsNullOrWhiteSpace(request.PostedBy))
            throw new ArgumentException("PostedBy is required.", nameof(request));

        if (request.GrandTotal <= 0m)
            throw new ArgumentOutOfRangeException(nameof(request), "GrandTotal must be greater than zero.");

        var alreadyPosted = await _financeDb.JournalEntries
            .AsNoTracking()
            .AnyAsync(
                j => j.SourceModule == SourceModuleName && j.SourceEntityId == request.PurchaseId,
                ct);

        if (alreadyPosted)
        {
            throw new InvalidOperationException(
                $"Purchase '{request.InvoiceNumber}' is already posted to the general ledger.");
        }

        var period = await _financeDb.FinancialPeriods
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.StartDate <= request.PurchaseDate && p.EndDate >= request.PurchaseDate, ct)
            ?? throw new InvalidOperationException(
                $"No financial period covers purchase date {request.PurchaseDate:yyyy-MM-dd}.");

        if (period.IsClosed)
        {
            throw new InvalidOperationException(
                $"Financial period '{period.Code}' is closed and cannot accept postings.");
        }

        var accountsByCode = await _financeDb.ChartOfAccounts
            .AsNoTracking()
            .Where(a => a.IsActive)
            .ToDictionaryAsync(a => a.Code, StringComparer.OrdinalIgnoreCase, ct);

        var voucherNumber = await AllocateVoucherNumberAsync(request.PurchaseDate, ct);

        var journalEntry = JournalEntry.Create(
            voucherNumber: voucherNumber,
            entryDate: request.PurchaseDate,
            financialPeriodId: period.Id,
            sourceModule: SourceModuleName,
            narration: $"Purchase invoice {request.InvoiceNumber.Trim()} ({request.PaymentMode})",
            sourceEntityId: request.PurchaseId);

        // Debit Medicine Purchases (5010)
        if (request.TaxableAmount > 0m)
        {
            var purchasesAccount = ResolveAccount(accountsByCode, MedicinePurchasesCode, "Medicine Purchases");
            journalEntry.AddLine(
                purchasesAccount.Id,
                debitAmount: request.TaxableAmount,
                creditAmount: 0m,
                description: $"Taxable purchase {request.InvoiceNumber.Trim()}");
        }

        // Debit Input GST (intra-state CGST/SGST or inter-state IGST)
        if (request.GstAmount > 0m)
        {
            if (request.IsInterState)
            {
                var igstAccount = ResolveAccount(accountsByCode, InputIgstCode, "Input IGST");
                journalEntry.AddLine(
                    igstAccount.Id,
                    debitAmount: request.GstAmount,
                    creditAmount: 0m,
                    description: $"Input IGST {request.InvoiceNumber.Trim()}");
            }
            else
            {
                var cgst = Math.Round(request.GstAmount / 2m, 2, MidpointRounding.AwayFromZero);
                var sgst = request.GstAmount - cgst;
                var cgstAccount = ResolveAccount(accountsByCode, InputCgstCode, "Input CGST");
                var sgstAccount = ResolveAccount(accountsByCode, InputSgstCode, "Input SGST");

                if (cgst > 0m)
                {
                    journalEntry.AddLine(
                        cgstAccount.Id,
                        debitAmount: cgst,
                        creditAmount: 0m,
                        description: $"Input CGST {request.InvoiceNumber.Trim()}");
                }

                if (sgst > 0m)
                {
                    journalEntry.AddLine(
                        sgstAccount.Id,
                        debitAmount: sgst,
                        creditAmount: 0m,
                        description: $"Input SGST {request.InvoiceNumber.Trim()}");
                }
            }
        }

        // Round-off adjustment (positive debits 6560; negative credits 6560)
        if (request.RoundOff != 0m)
        {
            var roundOffAccount = ResolveAccount(accountsByCode, RoundOffAccountCode, "Miscellaneous Expenses (Round Off)");
            if (request.RoundOff > 0m)
            {
                journalEntry.AddLine(
                    roundOffAccount.Id,
                    debitAmount: request.RoundOff,
                    creditAmount: 0m,
                    description: $"Round off {request.InvoiceNumber.Trim()}");
            }
            else
            {
                journalEntry.AddLine(
                    roundOffAccount.Id,
                    debitAmount: 0m,
                    creditAmount: Math.Abs(request.RoundOff),
                    description: $"Round off {request.InvoiceNumber.Trim()}");
            }
        }

        // Credit Accounts Payable (2100) for credit purchases, or Cash (1010) / Bank (1020) for paid purchases
        var normalizedPaymentMode = string.IsNullOrWhiteSpace(request.PaymentMode) ? "Credit" : request.PaymentMode.Trim();
        var isCredit = string.Equals(normalizedPaymentMode, "Credit", StringComparison.OrdinalIgnoreCase);
        var isCash = string.Equals(normalizedPaymentMode, "Cash", StringComparison.OrdinalIgnoreCase);

        if (isCredit)
        {
            var apAccount = ResolveAccount(accountsByCode, AccountsPayableCode, "Accounts Payable");
            journalEntry.AddLine(
                apAccount.Id,
                debitAmount: 0m,
                creditAmount: request.GrandTotal,
                partyType: request.SupplierId != Guid.Empty ? PartyType.Supplier : null,
                partyId: request.SupplierId != Guid.Empty ? request.SupplierId : null,
                description: $"Purchase {request.InvoiceNumber.Trim()} (Credit)");
        }
        else
        {
            var paymentCode = isCash ? CashAccountCode : BankAccountCode;
            var paymentAccount = ResolveAccount(accountsByCode, paymentCode, isCash ? "Cash in Hand" : "Primary Bank Account");
            journalEntry.AddLine(
                paymentAccount.Id,
                debitAmount: 0m,
                creditAmount: request.GrandTotal,
                description: $"Purchase {request.InvoiceNumber.Trim()} ({normalizedPaymentMode})");
        }

        var totalDebits = journalEntry.Lines.Sum(l => l.DebitAmount);
        var totalCredits = journalEntry.Lines.Sum(l => l.CreditAmount);
        if (totalDebits != totalCredits)
        {
            throw new InvalidOperationException(
                $"Journal entry for purchase '{request.InvoiceNumber}' is unbalanced (Debits: {totalDebits:N2}, Credits: {totalCredits:N2}).");
        }

        journalEntry.Post(_timeProvider, request.PostedBy, period);

        _financeDb.JournalEntries.Add(journalEntry);
        _financeDb.JournalEntryLines.AddRange(journalEntry.Lines);
        await _financeDb.SaveChangesAsync(ct);

        return new PurchasePostingResult(
            request.PurchaseId,
            journalEntry.Id,
            journalEntry.VoucherNumber,
            request.GrandTotal);
    }

    private static ChartOfAccount ResolveAccount(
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

    private async Task<string> AllocateVoucherNumberAsync(DateOnly purchaseDate, CancellationToken ct)
    {
        var fyStartYear = purchaseDate.Month >= 4 ? purchaseDate.Year : purchaseDate.Year - 1;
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
