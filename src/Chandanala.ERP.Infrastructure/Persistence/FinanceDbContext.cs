using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Domain.Finance.Entities;
using Microsoft.EntityFrameworkCore;

namespace Chandanala.ERP.Infrastructure.Persistence;

public sealed class FinanceDbContext : DbContext, IFinanceDbContext
{
    public FinanceDbContext(DbContextOptions<FinanceDbContext> options)
        : base(options)
    {
    }

    public DbSet<ChartOfAccount> ChartOfAccounts => Set<ChartOfAccount>();

    public DbSet<FinancialPeriod> FinancialPeriods => Set<FinancialPeriod>();

    public DbSet<VoucherSequence> VoucherSequences => Set<VoucherSequence>();

    public DbSet<JournalEntry> JournalEntries => Set<JournalEntry>();

    public DbSet<JournalEntryLine> JournalEntryLines => Set<JournalEntryLine>();

    public DbSet<ExpenseEntry> ExpenseEntries => Set<ExpenseEntry>();

    public DbSet<RecurringExpenseSchedule> RecurringExpenseSchedules => Set<RecurringExpenseSchedule>();

    public DbSet<ExpenseBudget> ExpenseBudgets => Set<ExpenseBudget>();

    public DbSet<FinancialCommitment> FinancialCommitments => Set<FinancialCommitment>();

    public DbSet<CommitmentInstalment> CommitmentInstalments => Set<CommitmentInstalment>();

    public DbSet<CommitmentPayment> CommitmentPayments => Set<CommitmentPayment>();

    public DbSet<CreditNote> CreditNotes => Set<CreditNote>();

    public DbSet<CreditNoteItem> CreditNoteItems => Set<CreditNoteItem>();

    public DbSet<DebitNote> DebitNotes => Set<DebitNote>();

    public DbSet<DebitNoteItem> DebitNoteItems => Set<DebitNoteItem>();

    public DbSet<PaymentVoucher> PaymentVouchers => Set<PaymentVoucher>();

    public DbSet<PaymentAllocation> PaymentAllocations => Set<PaymentAllocation>();

    public DbSet<ReceiptVoucher> ReceiptVouchers => Set<ReceiptVoucher>();

    public DbSet<ReceiptAllocation> ReceiptAllocations => Set<ReceiptAllocation>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(FinanceDbContext).Assembly,
            type => type.Namespace?.Contains(".Configurations.Finance") == true);
    }
}
