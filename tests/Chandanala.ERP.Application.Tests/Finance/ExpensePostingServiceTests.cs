using System.Linq.Expressions;
using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Application.Finance.Services;
using Chandanala.ERP.Domain.Finance.Entities;
using Chandanala.ERP.Domain.Finance.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;

namespace Chandanala.ERP.Application.Tests.Finance;

public sealed class ExpensePostingServiceTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 24, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task PostApprovedExpenseAsync_RejectsDraftExpense()
    {
        var harness = CreateHarness();
        var expense = CreateSampleExpense(
            harness,
            gstTreatment: GstTreatment.NoGst,
            taxable: 500m,
            cgst: 0m,
            sgst: 0m,
            igst: 0m,
            amountPaid: 500m);
        harness.Db.ExpenseEntries.Add(expense);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Service.PostApprovedExpenseAsync(expense.Id));

        Assert.Contains("approved", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, harness.Db.SaveChangesCalls);
        Assert.Empty(harness.Db.JournalEntries);
    }

    [Fact]
    public async Task PostApprovedExpenseAsync_RejectsPendingApprovalExpense()
    {
        var harness = CreateHarness();
        var expense = CreateSampleExpense(
            harness,
            gstTreatment: GstTreatment.NoGst,
            taxable: 500m,
            cgst: 0m,
            sgst: 0m,
            igst: 0m,
            amountPaid: 500m);
        expense.SubmitForApproval();
        harness.Db.ExpenseEntries.Add(expense);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Service.PostApprovedExpenseAsync(expense.Id));

        Assert.Contains("approved", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, harness.Db.SaveChangesCalls);
    }

    [Fact]
    public async Task PostApprovedExpenseAsync_RejectsAlreadyPostedExpense()
    {
        var harness = CreateHarness();
        var expense = CreateSampleExpense(
            harness,
            gstTreatment: GstTreatment.NoGst,
            taxable: 500m,
            cgst: 0m,
            sgst: 0m,
            igst: 0m,
            amountPaid: 500m);
        expense.SubmitForApproval();
        expense.Approve("Owner", harness.TimeProvider);
        expense.MarkPosted(Guid.NewGuid());
        harness.Db.ExpenseEntries.Add(expense);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Service.PostApprovedExpenseAsync(expense.Id));

        Assert.Contains("already posted", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, harness.Db.SaveChangesCalls);
    }

    [Fact]
    public async Task PostApprovedExpenseAsync_RejectsWhenNoOpenFinancialPeriodCoversExpenseDate()
    {
        var harness = CreateHarness(includeOpenPeriod: false);
        var expense = CreateSampleExpense(
            harness,
            gstTreatment: GstTreatment.NoGst,
            taxable: 500m,
            cgst: 0m,
            sgst: 0m,
            igst: 0m,
            amountPaid: 500m);
        expense.SubmitForApproval();
        expense.Approve("Owner", harness.TimeProvider);
        harness.Db.ExpenseEntries.Add(expense);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Service.PostApprovedExpenseAsync(expense.Id));

        Assert.Contains("period", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, harness.Db.SaveChangesCalls);
        Assert.Empty(harness.Db.JournalEntries);
    }

    [Fact]
    public async Task PostApprovedExpenseAsync_EligibleItc_SplitsDebitAcrossExpenseAndInputGst()
    {
        var harness = CreateHarness();
        var expense = CreateSampleExpense(
            harness,
            gstTreatment: GstTreatment.EligibleItc,
            taxable: 1000m,
            cgst: 90m,
            sgst: 90m,
            igst: 0m,
            amountPaid: 1180m);
        expense.SubmitForApproval();
        expense.Approve("Owner", harness.TimeProvider);
        harness.Db.ExpenseEntries.Add(expense);

        var result = await harness.Service.PostApprovedExpenseAsync(expense.Id);

        Assert.Equal(expense.Id, result.ExpenseEntryId);
        Assert.Equal(1180m, result.TotalAmount);
        Assert.Equal("JV-2627-0001", result.VoucherNumber);
        Assert.Equal(1, harness.Db.SaveChangesCalls);

        var je = Assert.Single(harness.Db.JournalEntries);
        Assert.Equal(JournalEntryStatus.Posted, je.Status);
        Assert.Equal(4, je.Lines.Count);
        Assert.Equal(1180m, je.Lines.Sum(l => l.DebitAmount));
        Assert.Equal(1180m, je.Lines.Sum(l => l.CreditAmount));

        Assert.Contains(je.Lines, l => l.AccountId == harness.ElectricityAccount.Id && l.DebitAmount == 1000m);
        Assert.Contains(je.Lines, l => l.AccountId == harness.InputCgstAccount.Id && l.DebitAmount == 90m);
        Assert.Contains(je.Lines, l => l.AccountId == harness.InputSgstAccount.Id && l.DebitAmount == 90m);
        Assert.Contains(je.Lines, l => l.AccountId == harness.CashAccount.Id && l.CreditAmount == 1180m);
    }

    [Fact]
    public async Task PostApprovedExpenseAsync_IneligibleItc_DebitsFullTotalToExpenseAccount()
    {
        var harness = CreateHarness();
        var expense = CreateSampleExpense(
            harness,
            gstTreatment: GstTreatment.IneligibleItc,
            taxable: 1000m,
            cgst: 90m,
            sgst: 90m,
            igst: 0m,
            amountPaid: 1180m);
        expense.SubmitForApproval();
        expense.Approve("Owner", harness.TimeProvider);
        harness.Db.ExpenseEntries.Add(expense);

        await harness.Service.PostApprovedExpenseAsync(expense.Id);

        var je = Assert.Single(harness.Db.JournalEntries);
        Assert.Equal(2, je.Lines.Count);
        Assert.Equal(1180m, je.Lines.Sum(l => l.DebitAmount));
        Assert.Equal(1180m, je.Lines.Sum(l => l.CreditAmount));

        Assert.Contains(je.Lines, l => l.AccountId == harness.ElectricityAccount.Id && l.DebitAmount == 1180m);
        Assert.DoesNotContain(je.Lines, l => l.AccountId == harness.InputCgstAccount.Id || l.AccountId == harness.InputSgstAccount.Id);
        Assert.Contains(je.Lines, l => l.AccountId == harness.CashAccount.Id && l.CreditAmount == 1180m);
    }

    [Fact]
    public async Task PostApprovedExpenseAsync_PartialPayment_CreditsPaymentAccountAndExpensesPayable()
    {
        var harness = CreateHarness();
        var expense = CreateSampleExpense(
            harness,
            gstTreatment: GstTreatment.NoGst,
            taxable: 1500m,
            cgst: 0m,
            sgst: 0m,
            igst: 0m,
            amountPaid: 600m,
            paymentMode: ExpensePaymentMode.Partial);
        expense.SubmitForApproval();
        expense.Approve("Owner", harness.TimeProvider);
        harness.Db.ExpenseEntries.Add(expense);

        var result = await harness.Service.PostApprovedExpenseAsync(expense.Id);

        var je = Assert.Single(harness.Db.JournalEntries);
        Assert.Equal(3, je.Lines.Count);
        Assert.Equal(1500m, je.Lines.Sum(l => l.DebitAmount));
        Assert.Equal(1500m, je.Lines.Sum(l => l.CreditAmount));

        Assert.Contains(je.Lines, l => l.AccountId == harness.ElectricityAccount.Id && l.DebitAmount == 1500m);
        Assert.Contains(je.Lines, l => l.AccountId == harness.CashAccount.Id && l.CreditAmount == 600m);
        Assert.Contains(je.Lines, l => l.AccountId == harness.ExpensesPayableAccount.Id && l.CreditAmount == 900m);

        Assert.Equal(ExpenseStatus.Posted, expense.Status);
        Assert.Equal(result.JournalEntryId, expense.JournalEntryId);
    }

    private static TestHarness CreateHarness(bool includeOpenPeriod = true)
    {
        var db = new FakeFinanceDbContext();
        var timeProvider = new FixedTimeProvider(FixedNow);

        var electricity = ChartOfAccount.Create("6030", "Electricity", AccountType.Expense, NormalBalance.Debit, isSystemAccount: true);
        var cash = ChartOfAccount.Create("1010", "Cash in Hand", AccountType.Asset, NormalBalance.Debit, isSystemAccount: true);
        var inputCgst = ChartOfAccount.Create("1301", "Input CGST", AccountType.Asset, NormalBalance.Debit, isSystemAccount: true);
        var inputSgst = ChartOfAccount.Create("1302", "Input SGST", AccountType.Asset, NormalBalance.Debit, isSystemAccount: true);
        var inputIgst = ChartOfAccount.Create("1303", "Input IGST", AccountType.Asset, NormalBalance.Debit, isSystemAccount: true);
        var expensesPayable = ChartOfAccount.Create("2110", "Expenses Payable", AccountType.Liability, NormalBalance.Credit, isSystemAccount: true);

        db.ChartOfAccounts.AddRange(electricity, cash, inputCgst, inputSgst, inputIgst, expensesPayable);
        if (includeOpenPeriod)
        {
            db.FinancialPeriods.Add(FinancialPeriod.Create(
                "2026-12",
                new DateOnly(2026, 12, 1),
                new DateOnly(2026, 12, 31)));
        }

        return new TestHarness(
            db,
            timeProvider,
            new ExpensePostingService(db, timeProvider),
            electricity,
            cash,
            inputCgst,
            inputSgst,
            expensesPayable);
    }

    private static ExpenseEntry CreateSampleExpense(
        TestHarness harness,
        GstTreatment gstTreatment,
        decimal taxable,
        decimal cgst,
        decimal sgst,
        decimal igst,
        decimal amountPaid,
        ExpensePaymentMode paymentMode = ExpensePaymentMode.Cash)
    {
        return ExpenseEntry.Create(
            expenseNumber: "EXP-2627-0001",
            expenseDate: new DateOnly(2026, 12, 24),
            expenseAccountId: harness.ElectricityAccount.Id,
            description: "Electricity bill",
            paidTo: "TGSPDCL",
            paymentMode: paymentMode,
            amountPaid: amountPaid,
            gstTreatment: gstTreatment,
            gstRatePercent: gstTreatment == GstTreatment.NoGst ? 0m : 18m,
            taxableAmount: taxable,
            cgstAmount: cgst,
            sgstAmount: sgst,
            igstAmount: igst,
            totalAmount: taxable + cgst + sgst + igst,
            enteredBy: "Pharmacist",
            paymentAccountId: harness.CashAccount.Id);
    }

    private sealed record TestHarness(
        FakeFinanceDbContext Db,
        TimeProvider TimeProvider,
        ExpensePostingService Service,
        ChartOfAccount ElectricityAccount,
        ChartOfAccount CashAccount,
        ChartOfAccount InputCgstAccount,
        ChartOfAccount InputSgstAccount,
        ChartOfAccount ExpensesPayableAccount);

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private sealed class FakeFinanceDbContext : IFinanceDbContext
    {
        public DbSet<ChartOfAccount> ChartOfAccounts { get; } = new InMemoryDbSet<ChartOfAccount>();
        public DbSet<FinancialPeriod> FinancialPeriods { get; } = new InMemoryDbSet<FinancialPeriod>();
        public DbSet<VoucherSequence> VoucherSequences { get; } = new InMemoryDbSet<VoucherSequence>();
        public DbSet<JournalEntry> JournalEntries { get; } = new InMemoryDbSet<JournalEntry>();
        public DbSet<JournalEntryLine> JournalEntryLines { get; } = new InMemoryDbSet<JournalEntryLine>();
        public DbSet<ExpenseEntry> ExpenseEntries { get; } = new InMemoryDbSet<ExpenseEntry>();
        public DbSet<RecurringExpenseSchedule> RecurringExpenseSchedules { get; } = new InMemoryDbSet<RecurringExpenseSchedule>();
        public DbSet<ExpenseBudget> ExpenseBudgets { get; } = new InMemoryDbSet<ExpenseBudget>();
        public DbSet<FinancialCommitment> FinancialCommitments { get; } = new InMemoryDbSet<FinancialCommitment>();
        public DbSet<CommitmentInstalment> CommitmentInstalments { get; } = new InMemoryDbSet<CommitmentInstalment>();
        public DbSet<CommitmentPayment> CommitmentPayments { get; } = new InMemoryDbSet<CommitmentPayment>();
        public DbSet<PaymentVoucher> PaymentVouchers { get; } = new InMemoryDbSet<PaymentVoucher>();
        public DbSet<ReceiptVoucher> ReceiptVouchers { get; } = new InMemoryDbSet<ReceiptVoucher>();
        public DbSet<CreditNote> CreditNotes { get; } = new InMemoryDbSet<CreditNote>();
        public DbSet<DebitNote> DebitNotes { get; } = new InMemoryDbSet<DebitNote>();

        public int SaveChangesCalls { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveChangesCalls++;
            return Task.FromResult(1);
        }
    }

    private sealed class InMemoryDbSet<TEntity> : DbSet<TEntity>, IQueryable<TEntity>, IAsyncEnumerable<TEntity>
        where TEntity : class
    {
        private readonly List<TEntity> _data = [];
        private readonly IQueryable<TEntity> _queryable;

        public InMemoryDbSet()
        {
            _queryable = _data.AsQueryable();
        }

        public override Microsoft.EntityFrameworkCore.Metadata.IEntityType EntityType => null!;

        public override Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry<TEntity> Add(TEntity entity)
        {
            _data.Add(entity);
            return null!;
        }

        public override void AddRange(params TEntity[] entities) => _data.AddRange(entities);

        public override void AddRange(IEnumerable<TEntity> entities) => _data.AddRange(entities);

        public IEnumerator<TEntity> GetEnumerator() => _data.GetEnumerator();

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => _data.GetEnumerator();

        public Type ElementType => _queryable.ElementType;

        public Expression Expression => _queryable.Expression;

        public IQueryProvider Provider => new TestAsyncQueryProvider<TEntity>(_queryable.Provider);

        public override IAsyncEnumerator<TEntity> GetAsyncEnumerator(CancellationToken cancellationToken = default)
            => new TestAsyncEnumerator<TEntity>(_data.GetEnumerator());
    }

    private sealed class TestAsyncQueryProvider<TEntity>(IQueryProvider inner) : IAsyncQueryProvider
    {
        public IQueryable CreateQuery(Expression expression)
            => new TestAsyncEnumerable<TEntity>(expression);

        public IQueryable<TElement> CreateQuery<TElement>(Expression expression)
            => new TestAsyncEnumerable<TElement>(expression);

        public object? Execute(Expression expression)
            => inner.Execute(expression);

        public TResult Execute<TResult>(Expression expression)
            => inner.Execute<TResult>(expression);

        public TResult ExecuteAsync<TResult>(Expression expression, CancellationToken cancellationToken = default)
        {
            var resultType = typeof(TResult).GetGenericArguments()[0];
            var executionResult = typeof(IQueryProvider)
                .GetMethod(nameof(IQueryProvider.Execute), 1, [typeof(Expression)])!
                .MakeGenericMethod(resultType)
                .Invoke(this, [expression]);

            return (TResult)typeof(Task)
                .GetMethod(nameof(Task.FromResult))!
                .MakeGenericMethod(resultType)
                .Invoke(null, [executionResult])!;
        }
    }

    private sealed class TestAsyncEnumerable<T> : EnumerableQuery<T>, IAsyncEnumerable<T>, IQueryable<T>
    {
        public TestAsyncEnumerable(Expression expression)
            : base(expression)
        {
        }

        public IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken cancellationToken = default)
            => new TestAsyncEnumerator<T>(this.AsEnumerable().GetEnumerator());

        IQueryProvider IQueryable.Provider => new TestAsyncQueryProvider<T>(this);
    }

    private sealed class TestAsyncEnumerator<T>(IEnumerator<T> inner) : IAsyncEnumerator<T>
    {
        public T Current => inner.Current;

        public ValueTask DisposeAsync()
        {
            inner.Dispose();
            return ValueTask.CompletedTask;
        }

        public ValueTask<bool> MoveNextAsync() => ValueTask.FromResult(inner.MoveNext());
    }
}
