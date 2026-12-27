using System.Linq.Expressions;
using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Application.Abstractions.Security;
using Chandanala.ERP.Application.Finance.Settlements;
using Chandanala.ERP.Domain.Finance.Entities;
using Chandanala.ERP.Domain.Finance.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query;

namespace Chandanala.ERP.Application.Tests.Finance;

public sealed class SettlementPostingServiceTests
{
    private static readonly DateOnly SettlementDate = new(2026, 7, 15);
    private static readonly DateTimeOffset FixedUtc = new(2026, 7, 15, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task SettlePaymentVoucherAsync_WhenApproved_CreatesBalancedApDebitCashCreditAndSettlesVoucher()
    {
        var (db, _, ap, cash, _, service) = CreateHarness();
        var supplierId = Guid.NewGuid();
        var voucher = PaymentVoucher.Create("PAY-2026-0001", supplierId, SettlementDate, PaymentMode.Cash, 1250m);
        voucher.Approve("finance-approver", FixedUtc.AddMinutes(-10));
        db.PaymentVouchers.Add(voucher);

        var result = await service.SettlePaymentVoucherAsync(
            new SettlePaymentVoucherRequest(voucher.Id, "treasury-operator", FixedUtc));

        Assert.Equal(VoucherSettlementStatus.Settled, result.Status);
        Assert.Equal(VoucherSettlementStatus.Settled, voucher.Status);
        Assert.Equal(result.JournalEntryId, voucher.LinkedJournalEntryId);

        var je = Assert.Single(db.JournalEntries);
        Assert.Equal(JournalEntryStatus.Posted, je.Status);
        Assert.Equal(1250m, je.Lines.Sum(l => l.DebitAmount));
        Assert.Equal(1250m, je.Lines.Sum(l => l.CreditAmount));
        Assert.Contains(je.Lines, l => l.AccountId == ap.Id && l.DebitAmount == 1250m && l.PartyType == PartyType.Supplier && l.PartyId == supplierId);
        Assert.Contains(je.Lines, l => l.AccountId == cash.Id && l.CreditAmount == 1250m);
    }

    [Fact]
    public async Task SettleReceiptVoucherAsync_WhenApproved_CreatesBalancedBankDebitArCreditAndSettlesVoucher()
    {
        var (db, ar, _, _, bank, service) = CreateHarness();
        var customerId = Guid.NewGuid();
        var voucher = ReceiptVoucher.Create("REC-2026-0001", customerId, SettlementDate, PaymentMode.Upi, 2400m);
        voucher.Approve("finance-approver", FixedUtc.AddMinutes(-10));
        db.ReceiptVouchers.Add(voucher);

        var result = await service.SettleReceiptVoucherAsync(
            new SettleReceiptVoucherRequest(voucher.Id, "treasury-operator", FixedUtc));

        Assert.Equal(VoucherSettlementStatus.Settled, result.Status);
        Assert.Equal(VoucherSettlementStatus.Settled, voucher.Status);
        Assert.Equal(result.JournalEntryId, voucher.LinkedJournalEntryId);

        var je = Assert.Single(db.JournalEntries);
        Assert.Equal(JournalEntryStatus.Posted, je.Status);
        Assert.Equal(2400m, je.Lines.Sum(l => l.DebitAmount));
        Assert.Equal(2400m, je.Lines.Sum(l => l.CreditAmount));
        Assert.Contains(je.Lines, l => l.AccountId == bank.Id && l.DebitAmount == 2400m);
        Assert.Contains(je.Lines, l => l.AccountId == ar.Id && l.CreditAmount == 2400m && l.PartyType == PartyType.Customer && l.PartyId == customerId);
    }

    [Theory]
    [InlineData(VoucherSettlementStatus.Draft)]
    [InlineData(VoucherSettlementStatus.PendingApproval)]
    [InlineData(VoucherSettlementStatus.Settled)]
    [InlineData(VoucherSettlementStatus.Cancelled)]
    public async Task SettleVouchers_WhenNotApproved_ThrowsAndCreatesNoJournalEntry(VoucherSettlementStatus targetStatus)
    {
        var (db, _, _, _, _, service) = CreateHarness();
        var pay = PaymentVoucher.Create("PAY-2026-0002", Guid.NewGuid(), SettlementDate, PaymentMode.Cash, 500m);
        var rec = ReceiptVoucher.Create("REC-2026-0002", Guid.NewGuid(), SettlementDate, PaymentMode.Upi, 500m);

        switch (targetStatus)
        {
            case VoucherSettlementStatus.PendingApproval:
                pay.SubmitForApproval();
                rec.SubmitForApproval();
                break;
            case VoucherSettlementStatus.Settled:
                pay.Approve("approver", FixedUtc.AddMinutes(-20));
                pay.MarkSettled("settler", Guid.NewGuid(), FixedUtc.AddMinutes(-10));
                rec.Approve("approver", FixedUtc.AddMinutes(-20));
                rec.MarkSettled("settler", Guid.NewGuid(), FixedUtc.AddMinutes(-10));
                break;
            case VoucherSettlementStatus.Cancelled:
                pay.Cancel("void");
                rec.Cancel("void");
                break;
        }

        db.PaymentVouchers.Add(pay);
        db.ReceiptVouchers.Add(rec);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.SettlePaymentVoucherAsync(new SettlePaymentVoucherRequest(pay.Id, "treasury-operator", FixedUtc)));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.SettleReceiptVoucherAsync(new SettleReceiptVoucherRequest(rec.Id, "treasury-operator", FixedUtc)));

        Assert.Empty(db.JournalEntries);
    }

    [Fact]
    public async Task SettleVouchers_WhenSettledByMatchesApprovedBy_ThrowsSeparationOfDutiesViolation()
    {
        var (db, _, _, _, _, service) = CreateHarness();
        var pay = PaymentVoucher.Create("PAY-2026-0003", Guid.NewGuid(), SettlementDate, PaymentMode.Cash, 700m);
        pay.Approve("treasury-operator", FixedUtc.AddMinutes(-5));
        db.PaymentVouchers.Add(pay);

        var rec = ReceiptVoucher.Create("REC-2026-0003", Guid.NewGuid(), SettlementDate, PaymentMode.Upi, 700m);
        rec.Approve("treasury-operator", FixedUtc.AddMinutes(-5));
        db.ReceiptVouchers.Add(rec);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.SettlePaymentVoucherAsync(new SettlePaymentVoucherRequest(pay.Id, "alice.manager", FixedUtc)));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.SettleReceiptVoucherAsync(new SettleReceiptVoucherRequest(rec.Id, "alice.manager", FixedUtc)));

        Assert.Empty(db.JournalEntries);
    }

    [Fact]
    public async Task SettleVouchers_WhenTargetGlAccountMissing_ThrowsAndCreatesNoJournalEntry()
    {
        var (db, _, _, _, _, service) = CreateHarness(includeBank: false);
        var rec = ReceiptVoucher.Create("REC-2026-0004", Guid.NewGuid(), SettlementDate, PaymentMode.BankTransfer, 900m);
        rec.Approve("approver", FixedUtc.AddMinutes(-5));
        db.ReceiptVouchers.Add(rec);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.SettleReceiptVoucherAsync(new SettleReceiptVoucherRequest(rec.Id, "treasury-operator", FixedUtc)));

        Assert.Empty(db.JournalEntries);
        Assert.Equal(VoucherSettlementStatus.Approved, rec.Status);
    }

    private static (
        FakeFinanceDbContext Db,
        ChartOfAccount Ar,
        ChartOfAccount Ap,
        ChartOfAccount Cash,
        ChartOfAccount Bank,
        SettlementPostingService Service) CreateHarness(bool includeBank = true)
    {
        var db = new FakeFinanceDbContext();
        var period = FinancialPeriod.Create("FY2026-27", new DateOnly(2026, 4, 1), new DateOnly(2027, 3, 31));
        db.FinancialPeriods.Add(period);

        var ar = ChartOfAccount.Create("1200", "Accounts Receivable", AccountType.Asset, NormalBalance.Debit);
        var ap = ChartOfAccount.Create("2100", "Accounts Payable", AccountType.Liability, NormalBalance.Credit);
        var cash = ChartOfAccount.Create("1010", "Cash in Hand", AccountType.Asset, NormalBalance.Debit);
        var bank = ChartOfAccount.Create("1020", "Bank Account", AccountType.Asset, NormalBalance.Debit);

        db.ChartOfAccounts.Add(ar);
        db.ChartOfAccounts.Add(ap);
        db.ChartOfAccounts.Add(cash);
        if (includeBank)
            db.ChartOfAccounts.Add(bank);

        var service = new SettlementPostingService(db, new FakeCurrentUser("treasury-id-1", "treasury-operator"), new FixedTimeProvider(FixedUtc));
        return (db, ar, ap, cash, bank, service);
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private sealed class FakeCurrentUser(string? userId, string? userName, bool isAuthenticated = true) : ICurrentUserService
    {
        public static FakeCurrentUser Anonymous => new(null, null, isAuthenticated: false);
        public string? UserId => userId;
        public string? UserName => userName;
        public IReadOnlyCollection<string> Roles => Array.Empty<string>();
        public bool IsAuthenticated => isAuthenticated;
        public bool HasRole(string role) => false;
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

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);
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

        public override IEntityType EntityType => null!;

        public override EntityEntry<TEntity> Add(TEntity entity)
        {
            _data.Add(entity);
            return null!;
        }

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
        public IQueryable CreateQuery(Expression expression) => new TestAsyncEnumerable<TEntity>(expression);

        public IQueryable<TElement> CreateQuery<TElement>(Expression expression) => new TestAsyncEnumerable<TElement>(expression);

        public object? Execute(Expression expression) => inner.Execute(expression);

        public TResult Execute<TResult>(Expression expression) => inner.Execute<TResult>(expression);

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
        public TestAsyncEnumerable(Expression expression) : base(expression)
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
