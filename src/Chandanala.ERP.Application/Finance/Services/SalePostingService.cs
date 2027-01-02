using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Application.Operations.Sales;
using Chandanala.ERP.Domain.Finance.Entities;
using Chandanala.ERP.Domain.Finance.Enums;
using Microsoft.EntityFrameworkCore;

namespace Chandanala.ERP.Application.Finance.Services;

public sealed class SalePostingService : ISalePostingService
{
    public const string SourceModuleName = "Sales";
    public const string CashAccountCode = "1010";
    public const string BankAccountCode = "1020";
    public const string AccountsReceivableCode = "1200";
    public const string OutputCgstCode = "2201";
    public const string OutputSgstCode = "2202";
    public const string OutputIgstCode = "2203";
    public const string RetailSalesCode = "4010";
    public const string WholesaleSalesCode = "4020";
    public const string RoundOffAccountCode = "6560";

    private readonly IFinanceDbContext _financeDb;
    private readonly TimeProvider _timeProvider;

    public SalePostingService(IFinanceDbContext financeDb, TimeProvider timeProvider)
    {
        _financeDb = financeDb ?? throw new ArgumentNullException(nameof(financeDb));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task<SalePostingResult> PostCompletedSaleAsync(
        PostCompletedSaleRequest request,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.SaleId == Guid.Empty)
            throw new ArgumentException("SaleId is required.", nameof(request));

        if (string.IsNullOrWhiteSpace(request.InvoiceNumber))
            throw new ArgumentException("InvoiceNumber is required.", nameof(request));

        if (string.IsNullOrWhiteSpace(request.PostedBy))
            throw new ArgumentException("PostedBy is required.", nameof(request));

        if (request.GrandTotal <= 0m)
            throw new ArgumentOutOfRangeException(nameof(request), "GrandTotal must be greater than zero.");

        var alreadyPosted = await _financeDb.JournalEntries
            .AsNoTracking()
            .AnyAsync(
                j => j.SourceModule == SourceModuleName && j.SourceEntityId == request.SaleId,
                ct);

        if (alreadyPosted)
        {
            throw new InvalidOperationException(
                $"Sale '{request.InvoiceNumber}' is already posted to the general ledger.");
        }

        var period = await _financeDb.FinancialPeriods
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.StartDate <= request.SaleDate && p.EndDate >= request.SaleDate, ct)
            ?? throw new InvalidOperationException(
                $"No financial period covers sale date {request.SaleDate:yyyy-MM-dd}.");

        if (period.IsClosed)
        {
            throw new InvalidOperationException(
                $"Financial period '{period.Code}' is closed and cannot accept postings.");
        }

        var accountsByCode = await _financeDb.ChartOfAccounts
            .AsNoTracking()
            .Where(a => a.IsActive)
            .ToDictionaryAsync(a => a.Code, StringComparer.OrdinalIgnoreCase, ct);

        var voucherNumber = await AllocateVoucherNumberAsync(request.SaleDate, ct);

        var journalEntry = JournalEntry.Create(
            voucherNumber: voucherNumber,
            entryDate: request.SaleDate,
            financialPeriodId: period.Id,
            sourceModule: SourceModuleName,
            narration: $"Sale invoice {request.InvoiceNumber.Trim()} ({request.PaymentMode})",
            sourceEntityId: request.SaleId);

        // Debit Cash / Bank / Accounts Receivable (1200) — one line per tender leg when split payments are supplied
        if (request.Payments is { Count: > 0 })
        {
            var normalizedLegs = SplitPaymentValidator.ValidateAndNormalize(
                request.Payments,
                request.GrandTotal,
                request.CustomerId);

            foreach (var leg in normalizedLegs)
            {
                if (leg.TenderMode == SplitPaymentValidator.Credit)
                {
                    var arAccount = ResolveAccount(accountsByCode, AccountsReceivableCode, "Accounts Receivable");
                    journalEntry.AddLine(
                        arAccount.Id,
                        debitAmount: leg.Amount,
                        creditAmount: 0m,
                        partyType: PartyType.Customer,
                        partyId: request.CustomerId!.Value,
                        description: $"Invoice {request.InvoiceNumber.Trim()} (CREDIT)");
                }
                else
                {
                    var isCashLeg = leg.TenderMode == SplitPaymentValidator.Cash;
                    var receiptCode = isCashLeg ? CashAccountCode : BankAccountCode;
                    var receiptAccount = ResolveAccount(accountsByCode, receiptCode, isCashLeg ? "Cash in Hand" : "Primary Bank Account");
                    var refSuffix = leg.ReferenceNo is not null ? $" Ref:{leg.ReferenceNo}" : string.Empty;
                    journalEntry.AddLine(
                        receiptAccount.Id,
                        debitAmount: leg.Amount,
                        creditAmount: 0m,
                        description: $"Invoice {request.InvoiceNumber.Trim()} ({leg.TenderMode}{refSuffix})");
                }
            }
        }
        else
        {
            var isCredit = string.Equals(request.PaymentMode?.Trim(), "Credit", StringComparison.OrdinalIgnoreCase);
            var isCash = string.Equals(request.PaymentMode?.Trim(), "Cash", StringComparison.OrdinalIgnoreCase);

            if (isCredit)
            {
                var arAccount = ResolveAccount(accountsByCode, AccountsReceivableCode, "Accounts Receivable");
                journalEntry.AddLine(
                    arAccount.Id,
                    debitAmount: request.GrandTotal,
                    creditAmount: 0m,
                    partyType: request.CustomerId.HasValue && request.CustomerId.Value != Guid.Empty ? PartyType.Customer : null,
                    partyId: request.CustomerId.HasValue && request.CustomerId.Value != Guid.Empty ? request.CustomerId : null,
                    description: $"Invoice {request.InvoiceNumber.Trim()} (Credit)");
            }
            else
            {
                var receiptCode = isCash ? CashAccountCode : BankAccountCode;
                var receiptAccount = ResolveAccount(accountsByCode, receiptCode, isCash ? "Cash in Hand" : "Primary Bank Account");
                journalEntry.AddLine(
                    receiptAccount.Id,
                    debitAmount: request.GrandTotal,
                    creditAmount: 0m,
                    description: $"Invoice {request.InvoiceNumber.Trim()} ({request.PaymentMode})");
            }
        }

        // Credit Sales Revenue
        if (request.Subtotal > 0m)
        {
            var salesCode = request.IsWholesale ? WholesaleSalesCode : RetailSalesCode;
            var salesAccount = ResolveAccount(accountsByCode, salesCode, request.IsWholesale ? "Wholesale Sales" : "Retail Sales");
            journalEntry.AddLine(
                salesAccount.Id,
                debitAmount: 0m,
                creditAmount: request.Subtotal,
                description: $"Taxable sales {request.InvoiceNumber.Trim()}");
        }

        // Credit Output GST (intra-state CGST/SGST or inter-state IGST)
        if (request.GstAmount > 0m)
        {
            if (request.IsInterState)
            {
                var igstAccount = ResolveAccount(accountsByCode, OutputIgstCode, "Output IGST");
                journalEntry.AddLine(
                    igstAccount.Id,
                    debitAmount: 0m,
                    creditAmount: request.GstAmount,
                    description: $"Output IGST {request.InvoiceNumber.Trim()}");
            }
            else
            {
                var cgst = Math.Round(request.GstAmount / 2m, 2, MidpointRounding.AwayFromZero);
                var sgst = request.GstAmount - cgst;
                var cgstAccount = ResolveAccount(accountsByCode, OutputCgstCode, "Output CGST");
                var sgstAccount = ResolveAccount(accountsByCode, OutputSgstCode, "Output SGST");

                if (cgst > 0m)
                {
                    journalEntry.AddLine(
                        cgstAccount.Id,
                        debitAmount: 0m,
                        creditAmount: cgst,
                        description: $"Output CGST {request.InvoiceNumber.Trim()}");
                }

                if (sgst > 0m)
                {
                    journalEntry.AddLine(
                        sgstAccount.Id,
                        debitAmount: 0m,
                        creditAmount: sgst,
                        description: $"Output SGST {request.InvoiceNumber.Trim()}");
                }
            }
        }

        // Round-off adjustment (positive credits 6560; negative debits 6560)
        if (request.RoundOff != 0m)
        {
            var roundOffAccount = ResolveAccount(accountsByCode, RoundOffAccountCode, "Miscellaneous Expenses (Round Off)");
            if (request.RoundOff > 0m)
            {
                journalEntry.AddLine(
                    roundOffAccount.Id,
                    debitAmount: 0m,
                    creditAmount: request.RoundOff,
                    description: $"Round off {request.InvoiceNumber.Trim()}");
            }
            else
            {
                journalEntry.AddLine(
                    roundOffAccount.Id,
                    debitAmount: Math.Abs(request.RoundOff),
                    creditAmount: 0m,
                    description: $"Round off {request.InvoiceNumber.Trim()}");
            }
        }

        var totalDebits = journalEntry.Lines.Sum(l => l.DebitAmount);
        var totalCredits = journalEntry.Lines.Sum(l => l.CreditAmount);
        if (totalDebits != totalCredits)
        {
            throw new InvalidOperationException(
                $"Journal entry for sale '{request.InvoiceNumber}' is unbalanced (Debits: {totalDebits:N2}, Credits: {totalCredits:N2}).");
        }

        journalEntry.Post(_timeProvider, request.PostedBy, period);

        _financeDb.JournalEntries.Add(journalEntry);
        _financeDb.JournalEntryLines.AddRange(journalEntry.Lines);
        await _financeDb.SaveChangesAsync(ct);

        return new SalePostingResult(
            request.SaleId,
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

    private async Task<string> AllocateVoucherNumberAsync(DateOnly saleDate, CancellationToken ct)
    {
        var fyStartYear = saleDate.Month >= 4 ? saleDate.Year : saleDate.Year - 1;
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
