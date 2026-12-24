using Chandanala.ERP.Domain.Finance.Entities;
using Microsoft.EntityFrameworkCore;

namespace Chandanala.ERP.Application.Abstractions.Persistence;

public interface IFinanceDbContext
{
    DbSet<ChartOfAccount> ChartOfAccounts { get; }

    DbSet<FinancialPeriod> FinancialPeriods { get; }

    DbSet<VoucherSequence> VoucherSequences { get; }

    DbSet<JournalEntry> JournalEntries { get; }

    DbSet<JournalEntryLine> JournalEntryLines { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
