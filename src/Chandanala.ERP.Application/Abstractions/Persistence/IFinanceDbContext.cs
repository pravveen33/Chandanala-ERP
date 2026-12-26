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

    DbSet<ExpenseEntry> ExpenseEntries { get; }

    DbSet<RecurringExpenseSchedule> RecurringExpenseSchedules { get; }

    DbSet<ExpenseBudget> ExpenseBudgets { get; }

    DbSet<FinancialCommitment> FinancialCommitments { get; }

    DbSet<CommitmentInstalment> CommitmentInstalments { get; }

    DbSet<CommitmentPayment> CommitmentPayments { get; }

    DbSet<PaymentVoucher> PaymentVouchers { get; }

    DbSet<ReceiptVoucher> ReceiptVouchers { get; }

    DbSet<CreditNote> CreditNotes { get; }

    DbSet<DebitNote> DebitNotes { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
