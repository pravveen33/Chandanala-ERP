using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Domain.Finance.Enums;
using Microsoft.EntityFrameworkCore;

namespace Chandanala.ERP.Application.Finance.Ledgers;

public sealed class PartyLedgerService : IPartyLedgerService
{
    public const string AccountsReceivableCode = "1200";
    public const string AccountsPayableCode = "2100";

    private readonly IFinanceDbContext _financeDb;

    public PartyLedgerService(IFinanceDbContext financeDb)
    {
        _financeDb = financeDb ?? throw new ArgumentNullException(nameof(financeDb));
    }

    public Task<PartyLedgerStatementDto> GetCustomerLedgerAsync(
        Guid customerId,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        CancellationToken ct = default) =>
        GetPartyLedgerAsync(PartyType.Customer, customerId, AccountsReceivableCode, fromDate, toDate, ct);

    public Task<PartyLedgerStatementDto> GetSupplierLedgerAsync(
        Guid supplierId,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        CancellationToken ct = default) =>
        GetPartyLedgerAsync(PartyType.Supplier, supplierId, AccountsPayableCode, fromDate, toDate, ct);

    public async Task<ControlAccountReconciliationDto> ReconcileControlAccountAsync(
        string controlAccountCode,
        CancellationToken ct = default)
    {
        var partyType = controlAccountCode?.Trim() switch
        {
            AccountsReceivableCode => PartyType.Customer,
            AccountsPayableCode => PartyType.Supplier,
            _ => throw new ArgumentException(
                $"Unsupported control account code '{controlAccountCode}'. Expected '{AccountsReceivableCode}' or '{AccountsPayableCode}'.",
                nameof(controlAccountCode))
        };

        var code = controlAccountCode.Trim();
        var account = await _financeDb.ChartOfAccounts
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Code == code, ct)
            ?? throw new InvalidOperationException($"Control account '{code}' was not found in Chart of Accounts.");

        var postedEntryIds = await _financeDb.JournalEntries
            .AsNoTracking()
            .Where(j => j.Status == JournalEntryStatus.Posted || j.Status == JournalEntryStatus.Reversed)
            .Select(j => j.Id)
            .ToListAsync(ct);

        if (postedEntryIds.Count == 0)
        {
            return new ControlAccountReconciliationDto(code, partyType, 0m, 0m, 0m, true);
        }

        var lines = await _financeDb.JournalEntryLines
            .AsNoTracking()
            .Where(l => postedEntryIds.Contains(l.JournalEntryId) && l.AccountId == account.Id)
            .ToListAsync(ct);

        var glBalance = lines.Sum(l => SignedAmount(partyType, l.DebitAmount, l.CreditAmount));
        var subLedgerTotal = lines
            .Where(l => l.PartyType == partyType && l.PartyId.HasValue && l.PartyId.Value != Guid.Empty)
            .Sum(l => SignedAmount(partyType, l.DebitAmount, l.CreditAmount));

        var variance = glBalance - subLedgerTotal;

        return new ControlAccountReconciliationDto(
            ControlAccountCode: code,
            PartyType: partyType,
            GlBalance: glBalance,
            SubLedgerTotal: subLedgerTotal,
            Variance: variance,
            IsReconciled: variance == 0m);
    }

    private async Task<PartyLedgerStatementDto> GetPartyLedgerAsync(
        PartyType partyType,
        Guid partyId,
        string controlAccountCode,
        DateOnly? fromDate,
        DateOnly? toDate,
        CancellationToken ct)
    {
        if (partyId == Guid.Empty)
            throw new ArgumentException("PartyId is required.", nameof(partyId));

        if (fromDate.HasValue && toDate.HasValue && fromDate.Value > toDate.Value)
            throw new ArgumentException("From date cannot be later than to date.", nameof(fromDate));

        var account = await _financeDb.ChartOfAccounts
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Code == controlAccountCode, ct);

        if (account is null)
        {
            return EmptyStatement(partyType, partyId, controlAccountCode);
        }

        var entriesQuery = _financeDb.JournalEntries
            .AsNoTracking()
            .Where(j => j.Status == JournalEntryStatus.Posted || j.Status == JournalEntryStatus.Reversed);

        if (toDate.HasValue)
        {
            var maxDate = toDate.Value;
            entriesQuery = entriesQuery.Where(j => j.EntryDate <= maxDate);
        }

        var entries = await entriesQuery
            .OrderBy(j => j.EntryDate)
            .ThenBy(j => j.VoucherNumber)
            .ToListAsync(ct);

        if (entries.Count == 0)
        {
            return EmptyStatement(partyType, partyId, controlAccountCode);
        }

        var entryIds = entries.Select(e => e.Id).ToList();
        var matchingLines = await _financeDb.JournalEntryLines
            .AsNoTracking()
            .Where(l => entryIds.Contains(l.JournalEntryId)
                        && l.AccountId == account.Id
                        && l.PartyType == partyType
                        && l.PartyId == partyId)
            .ToListAsync(ct);

        var linesByEntry = matchingLines
            .GroupBy(l => l.JournalEntryId)
            .ToDictionary(g => g.Key, g => g.ToList());

        decimal openingSigned = 0m;
        decimal runningSigned = 0m;
        decimal totalDebit = 0m;
        decimal totalCredit = 0m;
        var ledgerRows = new List<PartyLedgerEntryDto>();

        foreach (var entry in entries)
        {
            if (!linesByEntry.TryGetValue(entry.Id, out var entryLines))
            {
                continue;
            }

            foreach (var line in entryLines)
            {
                var signed = SignedAmount(partyType, line.DebitAmount, line.CreditAmount);
                if (fromDate.HasValue && entry.EntryDate < fromDate.Value)
                {
                    openingSigned += signed;
                    runningSigned += signed;
                    continue;
                }

                runningSigned += signed;
                totalDebit += line.DebitAmount;
                totalCredit += line.CreditAmount;

                ledgerRows.Add(new PartyLedgerEntryDto(
                    EntryDate: entry.EntryDate,
                    VoucherNumber: entry.VoucherNumber,
                    SourceModule: entry.SourceModule,
                    Narration: string.IsNullOrWhiteSpace(line.Description) ? entry.Narration : line.Description,
                    DebitAmount: line.DebitAmount,
                    CreditAmount: line.CreditAmount,
                    RunningBalance: Math.Abs(runningSigned),
                    BalanceSide: FormatSide(partyType, runningSigned)));
            }
        }

        return new PartyLedgerStatementDto(
            PartyType: partyType,
            PartyId: partyId,
            ControlAccountCode: controlAccountCode,
            OpeningBalance: Math.Abs(openingSigned),
            TotalDebit: totalDebit,
            TotalCredit: totalCredit,
            ClosingBalance: Math.Abs(runningSigned),
            BalanceSide: FormatSide(partyType, runningSigned),
            IsAdvance: runningSigned < 0m,
            Entries: ledgerRows);
    }

    private static decimal SignedAmount(PartyType partyType, decimal debit, decimal credit) =>
        partyType == PartyType.Customer ? debit - credit : credit - debit;

    private static string FormatSide(PartyType partyType, decimal signedBalance)
    {
        if (signedBalance == 0m)
        {
            return partyType == PartyType.Customer ? "Dr" : "Cr";
        }

        if (partyType == PartyType.Customer)
        {
            return signedBalance > 0m ? "Dr" : "Cr";
        }

        return signedBalance > 0m ? "Cr" : "Dr";
    }

    private static PartyLedgerStatementDto EmptyStatement(
        PartyType partyType,
        Guid partyId,
        string controlAccountCode) =>
        new(
            PartyType: partyType,
            PartyId: partyId,
            ControlAccountCode: controlAccountCode,
            OpeningBalance: 0m,
            TotalDebit: 0m,
            TotalCredit: 0m,
            ClosingBalance: 0m,
            BalanceSide: partyType == PartyType.Customer ? "Dr" : "Cr",
            IsAdvance: false,
            Entries: []);
}
