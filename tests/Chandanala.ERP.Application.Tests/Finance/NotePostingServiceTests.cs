using System.Linq.Expressions;
using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Application.Abstractions.Security;
using Chandanala.ERP.Application.Finance.Notes;
using Chandanala.ERP.Domain.Finance.Entities;
using Chandanala.ERP.Domain.Finance.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query;

namespace Chandanala.ERP.Application.Tests.Finance;

public sealed class NotePostingServiceTests
{
    private static readonly DateOnly NoteDate = new(2026, 7, 15);
    private static readonly DateTimeOffset FixedUtc = new(2026, 7, 15, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task PostCreditNoteAsync_ApprovedSalesCreditNote_CreatesBalancedEntryCreditsArAndLinksNote()
    {
        var (db, ar, _, salesReturn, _, outputGst, _, service) = CreateHarness();
        var customerId = Guid.NewGuid();
        var note = CreditNote.Create(
            "CN-S-001",
            CreditNoteType.SalesReturn,
            NoteDocumentCategory.GstStatutory,
            NoteDate,
            1120m,
            "Customer return",
            customerId: customerId);
        note.AddItem(Guid.NewGuid(), Guid.NewGuid(), "B1", 2m, 500m, 120m, 1120m);
        note.SubmitForApproval();
        note.Approve("approver-1", FixedUtc.AddMinutes(-5));
        db.CreditNotes.Add(note);

        var result = await service.PostCreditNoteAsync(new PostCreditNoteRequest(note.Id, "poster-1"));

        Assert.Equal(NoteWorkflowStatus.PendingCollection, result.Status);
        Assert.Equal(NoteDocumentCategory.GstStatutory, result.DocumentCategory);
        Assert.Equal(result.JournalEntryId, note.LinkedJournalEntryId);

        var je = Assert.Single(db.JournalEntries);
        Assert.StartsWith("[GST Statutory]", je.Narration);
        Assert.Equal(1120m, je.Lines.Sum(l => l.DebitAmount));
        Assert.Equal(1120m, je.Lines.Sum(l => l.CreditAmount));
        Assert.Contains(je.Lines, l => l.AccountId == salesReturn.Id && l.DebitAmount == 1000m);
        Assert.Contains(je.Lines, l => l.AccountId == outputGst.Id && l.DebitAmount == 120m);
        Assert.Contains(je.Lines, l => l.AccountId == ar.Id && l.CreditAmount == 1120m && l.PartyType == PartyType.Customer && l.PartyId == customerId);
    }

    [Fact]
    public async Task PostCreditNoteAsync_ApprovedPurchaseCreditNote_CreatesBalancedEntryDebitsApAndMarksInternalCommercial()
    {
        var (db, _, ap, _, purchaseReturn, _, _, service) = CreateHarness();
        var supplierId = Guid.NewGuid();
        var note = CreditNote.Create(
            "CN-P-001",
            CreditNoteType.SupplierAdjustment,
            NoteDocumentCategory.InternalCommercial,
            NoteDate,
            800m,
            "Commercial rebate",
            supplierId: supplierId);
        note.SubmitForApproval();
        note.Approve("approver-1", FixedUtc.AddMinutes(-5));
        db.CreditNotes.Add(note);

        var result = await service.PostCreditNoteAsync(new PostCreditNoteRequest(note.Id, "poster-1"));

        Assert.Equal(NoteWorkflowStatus.PendingSettlement, result.Status);
        Assert.Equal(NoteDocumentCategory.InternalCommercial, result.DocumentCategory);
        Assert.Equal(result.JournalEntryId, note.LinkedJournalEntryId);

        var je = Assert.Single(db.JournalEntries);
        Assert.StartsWith("[Internal Commercial]", je.Narration);
        Assert.Equal(800m, je.Lines.Sum(l => l.DebitAmount));
        Assert.Equal(800m, je.Lines.Sum(l => l.CreditAmount));
        Assert.Contains(je.Lines, l => l.AccountId == ap.Id && l.DebitAmount == 800m && l.PartyType == PartyType.Supplier && l.PartyId == supplierId);
        Assert.Contains(je.Lines, l => l.AccountId == purchaseReturn.Id && l.CreditAmount == 800m);
    }

    [Fact]
    public async Task PostDebitNoteAsync_ApprovedSupplierDebitNote_CreatesBalancedEntryDebitsApAndLinksNote()
    {
        var (db, _, ap, _, purchaseReturn, _, inputGst, service) = CreateHarness();
        var supplierId = Guid.NewGuid();
        var note = DebitNote.Create(
            "DN-P-001",
            supplierId,
            NoteDocumentCategory.GstStatutory,
            NoteDate,
            560m,
            "Shortage claim");
        note.AddItem(Guid.NewGuid(), Guid.NewGuid(), "B2", 1m, 500m, 60m, 560m);
        note.SubmitForApproval();
        note.Approve("approver-1", FixedUtc.AddMinutes(-5));
        db.DebitNotes.Add(note);

        var result = await service.PostDebitNoteAsync(new PostDebitNoteRequest(note.Id, "poster-1"));

        Assert.Equal(NoteWorkflowStatus.PendingSettlement, result.Status);
        Assert.Equal(result.JournalEntryId, note.LinkedJournalEntryId);

        var je = Assert.Single(db.JournalEntries);
        Assert.StartsWith("[GST Statutory]", je.Narration);
        Assert.Equal(560m, je.Lines.Sum(l => l.DebitAmount));
        Assert.Equal(560m, je.Lines.Sum(l => l.CreditAmount));
        Assert.Contains(je.Lines, l => l.AccountId == ap.Id && l.DebitAmount == 560m && l.PartyType == PartyType.Supplier && l.PartyId == supplierId);
        Assert.Contains(je.Lines, l => l.AccountId == purchaseReturn.Id && l.CreditAmount == 500m);
        Assert.Contains(je.Lines, l => l.AccountId == inputGst.Id && l.CreditAmount == 60m);
    }

    [Fact]
    public async Task PostNote_WhenNotApprovedOrAlreadyPostedOrSameApprover_ThrowsAndCreatesNoJournalEntry()
    {
        var (db, _, _, _, _, _, _, service) = CreateHarness();
        var draftCn = CreditNote.Create("CN-DRAFT", CreditNoteType.SalesReturn, NoteDocumentCategory.InternalCommercial, NoteDate, 100m, "draft", customerId: Guid.NewGuid());
        var sameActorDn = DebitNote.Create("DN-SOD", Guid.NewGuid(), NoteDocumentCategory.InternalCommercial, NoteDate, 100m, "sod");
        sameActorDn.SubmitForApproval();
        sameActorDn.Approve("poster-1", FixedUtc.AddMinutes(-5));

        var alreadyPostedCn = CreditNote.Create("CN-POSTED", CreditNoteType.PurchaseReturn, NoteDocumentCategory.InternalCommercial, NoteDate, 100m, "posted", supplierId: Guid.NewGuid());
        alreadyPostedCn.SubmitForApproval();
        alreadyPostedCn.Approve("Alice", FixedUtc.AddMinutes(-5));
        alreadyPostedCn.LinkJournalEntry(Guid.NewGuid());

        db.CreditNotes.Add(draftCn);
        db.CreditNotes.Add(alreadyPostedCn);
        db.DebitNotes.Add(sameActorDn);

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.PostCreditNoteAsync(new PostCreditNoteRequest(draftCn.Id, "poster-1")));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.PostCreditNoteAsync(new PostCreditNoteRequest(alreadyPostedCn.Id, "poster-1")));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.PostDebitNoteAsync(new PostDebitNoteRequest(sameActorDn.Id, "alice")));

        Assert.Empty(db.JournalEntries);
    }

    private static (
        FakeFinanceDbContext Db,
        ChartOfAccount Ar,
        ChartOfAccount Ap,
        ChartOfAccount SalesReturn,
        ChartOfAccount PurchaseReturn,
        ChartOfAccount OutputGst,
        ChartOfAccount InputGst,
        NotePostingService Service) CreateHarness()
    {
        var db = new FakeFinanceDbContext();
        db.FinancialPeriods.Add(FinancialPeriod.Create("FY2026-27", new DateOnly(2026, 4, 1), new DateOnly(2027, 3, 31)));

        var ar = ChartOfAccount.Create("1200", "Accounts Receivable", AccountType.Asset, NormalBalance.Debit);
        var ap = ChartOfAccount.Create("2100", "Accounts Payable", AccountType.Liability, NormalBalance.Credit);
        var salesReturn = ChartOfAccount.Create("4010", "Retail Sales", AccountType.Revenue, NormalBalance.Credit);
        var purchaseReturn = ChartOfAccount.Create("5010", "Medicine Purchases", AccountType.Expense, NormalBalance.Debit);
        var outputGst = ChartOfAccount.Create("2201", "Output GST", AccountType.Liability, NormalBalance.Credit);
        var inputGst = ChartOfAccount.Create("1301", "Input CGST", AccountType.Asset, NormalBalance.Debit);

        db.ChartOfAccounts.Add(ar);
        db.ChartOfAccounts.Add(ap);
        db.ChartOfAccounts.Add(salesReturn);
        db.ChartOfAccounts.Add(purchaseReturn);
        db.ChartOfAccounts.Add(outputGst);
        db.ChartOfAccounts.Add(inputGst);

        return (db, ar, ap, salesReturn, purchaseReturn, outputGst, inputGst, new NotePostingService(db, new FakeCurrentUser("poster-id-1", "poster-1"), new FixedTimeProvider(FixedUtc)));
    }

    [Fact]
    public async Task PostCreditNoteAsync_WhenUnauthenticated_ThrowsUnauthorizedAccessException()
    {
        var (db, _, _, _, _, _, _, _) = CreateHarness();
        var note = CreditNote.Create("CN-UNAUTH", CreditNoteType.SalesReturn, NoteDocumentCategory.InternalCommercial, NoteDate, 100m, "unauth", customerId: Guid.NewGuid());
        note.SubmitForApproval();
        note.Approve("approver-1", FixedUtc.AddMinutes(-5));
        db.CreditNotes.Add(note);

        var unauthService = new NotePostingService(db, FakeCurrentUser.Anonymous, new FixedTimeProvider(FixedUtc));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            unauthService.PostCreditNoteAsync(new PostCreditNoteRequest(note.Id, "spoofed-poster")));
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
