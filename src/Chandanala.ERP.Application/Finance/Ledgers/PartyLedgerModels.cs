using Chandanala.ERP.Domain.Finance.Enums;

namespace Chandanala.ERP.Application.Finance.Ledgers;

public sealed record PartyLedgerEntryDto(
    DateOnly EntryDate,
    string VoucherNumber,
    string SourceModule,
    string Narration,
    decimal DebitAmount,
    decimal CreditAmount,
    decimal RunningBalance,
    string BalanceSide);

public sealed record PartyLedgerStatementDto(
    PartyType PartyType,
    Guid PartyId,
    string ControlAccountCode,
    decimal OpeningBalance,
    decimal TotalDebit,
    decimal TotalCredit,
    decimal ClosingBalance,
    string BalanceSide,
    bool IsAdvance,
    IReadOnlyList<PartyLedgerEntryDto> Entries);

public sealed record ControlAccountReconciliationDto(
    string ControlAccountCode,
    PartyType PartyType,
    decimal GlBalance,
    decimal SubLedgerTotal,
    decimal Variance,
    bool IsReconciled);
