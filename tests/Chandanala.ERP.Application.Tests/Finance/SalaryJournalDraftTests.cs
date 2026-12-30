using System.Collections;
using System.Linq.Expressions;
using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Application.Finance.Services;
using Chandanala.ERP.Domain.Finance.Entities;
using Chandanala.ERP.Domain.Finance.Enums;
using Chandanala.ERP.Domain.Operations.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;

namespace Chandanala.ERP.Application.Tests.Finance;

public sealed class SalaryJournalDraftTests
{
    private static readonly DateTime NowUtc = new(2026, 12, 30, 9, 0, 0, DateTimeKind.Utc);

    private static FakeFinanceDbContext CreateSeededFinanceDb(bool includeDeductionsAccount = true, bool includeSalaryPayable = true)
    {
        var db = new FakeFinanceDbContext();
        db.AccountList.Add(ChartOfAccount.Create("6410", "Staff Salary", AccountType.Expense, NormalBalance.Debit, isSystemAccount: true));
        if (includeSalaryPayable)
            db.AccountList.Add(ChartOfAccount.Create("2150", "Salary Payable", AccountType.Liability, NormalBalance.Credit, isSystemAccount: true));
        if (includeDeductionsAccount)
            db.AccountList.Add(ChartOfAccount.Create("2110", "Expenses Payable", AccountType.Liability, NormalBalance.Credit, isSystemAccount: true));

        db.PeriodList.Add(FinancialPeriod.Create("FY2026-27", new DateOnly(2026, 4, 1), new DateOnly(2027, 3, 31)));
        return db;
    }

    private static SalaryRun CreateApprovedRun(decimal baseSalary = 30000m, decimal bonus = 2000m, decimal deductions = 1500m)
    {
        var run = SalaryRun.Create("SAL-202612-01", 2026, 12);
        run.AddSlip(Guid.NewGuid(), baseSalary, workingDays: 30m, presentDays: 30m, bonus: bonus, deductions: deductions);
        run.Approve(NowUtc);
        return run;
    }

    [Fact]
    public async Task CreateDraftAsync_CreatesBalancedDraftEntryAndNeverAutoPosts()
    {
        var db = CreateSeededFinanceDb();
        var service = new SalaryJournalDraftService(db, new FakeTimeProvider(new DateTimeOffset(NowUtc)));
        var run = CreateApprovedRun(baseSalary: 30000m, bonus: 2000m, deductions: 1500m);

        var result = await service.CreateDraftAsync(run);

        Assert.False(result.AlreadyExists);
        Assert.Equal("PAYROLL-SAL-202612-01-202612", result.VoucherNumber);
        Assert.Equal(32000m, result.TotalDebit);
        Assert.Equal(32000m, result.TotalCredit);

        var entry = Assert.Single(db.JournalEntryList);
        Assert.Equal(JournalEntryStatus.Draft, entry.Status);
        Assert.Null(entry.PostedAt);
        Assert.Equal(SalaryJournalDraftService.SourceModuleName, entry.SourceModule);
        Assert.Equal(run.Id, entry.SourceEntityId);
        Assert.Equal(3, db.JournalEntryLineList.Count);
    }

    [Fact]
    public async Task CreateDraftAsync_IsIdempotentOnRepeatedCalls()
    {
        var db = CreateSeededFinanceDb();
        var service = new SalaryJournalDraftService(db, new FakeTimeProvider(new DateTimeOffset(NowUtc)));
        var run = CreateApprovedRun(baseSalary: 25000m, bonus: 0m, deductions: 0m);

        var first = await service.CreateDraftAsync(run);
        var second = await service.CreateDraftAsync(run);

        Assert.False(first.AlreadyExists);
        Assert.True(second.AlreadyExists);
        Assert.Equal(first.JournalEntryId, second.JournalEntryId);
        Assert.Single(db.JournalEntryList);
        Assert.Equal(2, db.JournalEntryLineList.Count);
    }

    [Fact]
    public async Task CreateDraftAsync_RejectsDraftOrCancelledRunsAndMissingCoaAccounts()
    {
        var db = CreateSeededFinanceDb();
        var service = new SalaryJournalDraftService(db, new FakeTimeProvider(new DateTimeOffset(NowUtc)));

        var draftRun = SalaryRun.Create("SAL-DRAFT", 2026, 12);
        draftRun.AddSlip(Guid.NewGuid(), 10000m, 30m, 30m);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateDraftAsync(draftRun));

        var cancelledRun = SalaryRun.Create("SAL-CANC", 2026, 12);
        cancelledRun.Cancel(NowUtc);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateDraftAsync(cancelledRun));

        var zeroRun = SalaryRun.Create("SAL-ZERO", 2026, 12);
        zeroRun.AddSlip(Guid.NewGuid(), 0m, 30m, 30m);
        zeroRun.Approve(NowUtc);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateDraftAsync(zeroRun));

        var missingPayableDb = CreateSeededFinanceDb(includeSalaryPayable: false);
        var missingPayableService = new SalaryJournalDraftService(missingPayableDb, new FakeTimeProvider(new DateTimeOffset(NowUtc)));
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => missingPayableService.CreateDraftAsync(CreateApprovedRun()));
        Assert.Contains("2150", ex.Message);

        var missingDeductionsDb = CreateSeededFinanceDb(includeDeductionsAccount: false);
        var missingDeductionsService = new SalaryJournalDraftService(missingDeductionsDb, new FakeTimeProvider(new DateTimeOffset(NowUtc)));
        var ex2 = await Assert.ThrowsAsync<InvalidOperationException>(() => missingDeductionsService.CreateDraftAsync(CreateApprovedRun(deductions: 500m)));
        Assert.Contains("2110", ex2.Message);
    }

    private sealed class FakeTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class FakeFinanceDbContext : IFinanceDbContext
    {
        public List<ChartOfAccount> AccountList { get; } = [];
        public List<FinancialPeriod> PeriodList { get; } = [];
        public List<JournalEntry> JournalEntryList { get; } = [];
        public List<JournalEntryLine> JournalEntryLineList { get; } = [];

        public DbSet<ChartOfAccount> ChartOfAccounts => new AsyncDbSet<ChartOfAccount>(AccountList);
        public DbSet<FinancialPeriod> FinancialPeriods => new AsyncDbSet<FinancialPeriod>(PeriodList);
        public DbSet<VoucherSequence> VoucherSequences => throw new NotSupportedException();
        public DbSet<JournalEntry> JournalEntries => new AsyncDbSet<JournalEntry>(JournalEntryList);
        public DbSet<JournalEntryLine> JournalEntryLines => new AsyncDbSet<JournalEntryLine>(JournalEntryLineList);
        public DbSet<ExpenseEntry> ExpenseEntries => throw new NotSupportedException();
        public DbSet<RecurringExpenseSchedule> RecurringExpenseSchedules => throw new NotSupportedException();
        public DbSet<ExpenseBudget> ExpenseBudgets => throw new NotSupportedException();
        public DbSet<FinancialCommitment> FinancialCommitments => throw new NotSupportedException();
        public DbSet<CommitmentInstalment> CommitmentInstalments => throw new NotSupportedException();
        public DbSet<CommitmentPayment> CommitmentPayments => throw new NotSupportedException();
        public DbSet<PaymentVoucher> PaymentVouchers => throw new NotSupportedException();
        public DbSet<ReceiptVoucher> ReceiptVouchers => throw new NotSupportedException();
        public DbSet<CreditNote> CreditNotes => throw new NotSupportedException();
        public DbSet<DebitNote> DebitNotes => throw new NotSupportedException();

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);
    }

    private sealed class AsyncDbSet<T>(List<T> data) : DbSet<T>, IQueryable<T>, IAsyncEnumerable<T>
        where T : class
    {
        private readonly IQueryable<T> _queryable = data.AsQueryable();

        public override Microsoft.EntityFrameworkCore.Metadata.IEntityType EntityType => throw new NotSupportedException();

        public override Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry<T> Add(T entity)
        {
            data.Add(entity);
            return null!;
        }

        public override void AddRange(IEnumerable<T> entities) => data.AddRange(entities);

        public Type ElementType => _queryable.ElementType;
        public Expression Expression => _queryable.Expression;
        public IQueryProvider Provider => new AsyncQueryProvider<T>(_queryable.Provider);
        public IEnumerator<T> GetEnumerator() => data.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => data.GetEnumerator();
        public override IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken cancellationToken = default) =>
            new AsyncEnumerator<T>(data.GetEnumerator());
    }

    private sealed class AsyncQueryProvider<TEntity>(IQueryProvider inner) : IAsyncQueryProvider
    {
        public IQueryable CreateQuery(Expression expression) => new AsyncEnumerable<TEntity>(expression);
        public IQueryable<TElement> CreateQuery<TElement>(Expression expression) => new AsyncEnumerable<TElement>(expression);
        public object? Execute(Expression expression) => inner.Execute(expression);
        public TResult Execute<TResult>(Expression expression) => inner.Execute<TResult>(expression);
        public TResult ExecuteAsync<TResult>(Expression expression, CancellationToken cancellationToken = default)
        {
            var resultType = typeof(TResult).GetGenericArguments()[0];
            var exec = typeof(IQueryProvider).GetMethods()
                .Single(m => m.Name == nameof(IQueryProvider.Execute) && m.IsGenericMethod && m.GetParameters().Length == 1)
                .MakeGenericMethod(resultType)
                .Invoke(inner, [expression]);

            return (TResult)typeof(Task).GetMethod(nameof(Task.FromResult))!.MakeGenericMethod(resultType).Invoke(null, [exec])!;
        }
    }

    private sealed class AsyncEnumerable<T>(Expression expression) : EnumerableQuery<T>(expression), IAsyncEnumerable<T>, IQueryable<T>
    {
        public IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken cancellationToken = default) =>
            new AsyncEnumerator<T>(this.AsEnumerable().GetEnumerator());
        IQueryProvider IQueryable.Provider => new AsyncQueryProvider<T>(this);
    }

    private sealed class AsyncEnumerator<T>(IEnumerator<T> inner) : IAsyncEnumerator<T>
    {
        public T Current => inner.Current;
        public ValueTask<bool> MoveNextAsync() => new(inner.MoveNext());
        public ValueTask DisposeAsync()
        {
            inner.Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
