using System.Linq.Expressions;
using System.Text.Json;
using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Application.Abstractions.Security;
using Chandanala.ERP.Application.Core.ModuleToggles;
using Chandanala.ERP.Application.DocIntel;
using Chandanala.ERP.Application.DocIntel.Models;
using Chandanala.ERP.Application.DocIntel.Services;
using Chandanala.ERP.Domain.DocIntel.Entities;
using Chandanala.ERP.Domain.DocIntel.Enums;
using Chandanala.ERP.Domain.Finance.Entities;
using Chandanala.ERP.Domain.Finance.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;

namespace Chandanala.ERP.Application.Tests.DocIntel;

public sealed class DocumentProposalHandoffServiceTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 25, 10, 30, 0, TimeSpan.Zero);

    [Fact]
    public async Task HandOffExpenseProposalAsync_RejectsDraftRejectedAndCommitmentProposals()
    {
        var (docDb, financeDb, service) = CreateHarness();
        var doc = CreateSampleDocument();
        docDb.Documents.Add(doc);

        var payloadJson = CreateExpensePayloadJson();
        var draft = DocumentProposal.Create(doc.Id, Guid.NewGuid(), DocumentType.ExpenseBill, payloadJson, 0.90m);
        var rejected = DocumentProposal.Create(doc.Id, Guid.NewGuid(), DocumentType.ExpenseBill, payloadJson, 0.90m);
        rejected.Reject("reviewer", "Invalid bill", FixedNow);
        var commitment = DocumentProposal.Create(doc.Id, Guid.NewGuid(), DocumentType.ChitReceipt, "{}", 0.90m);
        commitment.Approve("reviewer", FixedNow);

        docDb.DocumentProposals.Add(draft);
        docDb.DocumentProposals.Add(rejected);
        docDb.DocumentProposals.Add(commitment);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.HandOffExpenseProposalAsync(draft.Id, "operator"));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.HandOffExpenseProposalAsync(rejected.Id, "operator"));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.HandOffExpenseProposalAsync(commitment.Id, "operator"));

        Assert.Empty(financeDb.ExpenseEntries);
        Assert.Empty(financeDb.JournalEntries);
    }

    [Fact]
    public async Task HandOffExpenseProposalAsync_RejectsUnauthenticatedActor()
    {
        var (docDb, financeDb, _) = CreateHarness();
        var proposal = DocumentProposal.Create(Guid.NewGuid(), Guid.NewGuid(), DocumentType.ExpenseBill, CreateExpensePayloadJson(), 0.92m);
        proposal.Approve("reviewer", FixedNow);
        docDb.DocumentProposals.Add(proposal);

        var unauthService = new DocumentProposalHandoffService(
            docDb,
            financeDb,
            new AlwaysEnabledModuleToggleService(),
            FakeCurrentUser.Anonymous,
            new FixedTimeProvider(FixedNow));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            unauthService.HandOffExpenseProposalAsync(proposal.Id, "spoofed-operator"));

        Assert.Empty(financeDb.ExpenseEntries);
        Assert.Empty(financeDb.JournalEntries);
    }

    [Fact]
    public async Task HandOffExpenseProposalAsync_CreatesPendingApprovalExpense_WithoutJournalEntry_AndBlocksDuplicates()
    {
        var (docDb, financeDb, service) = CreateHarness();
        var doc = CreateSampleDocument();
        docDb.Documents.Add(doc);

        var proposal = DocumentProposal.Create(doc.Id, Guid.NewGuid(), DocumentType.ExpenseBill, CreateExpensePayloadJson(), 0.94m);
        proposal.Approve("Dr. Rao", FixedNow);
        docDb.DocumentProposals.Add(proposal);

        var result = await service.HandOffExpenseProposalAsync(proposal.Id, "Cashier");

        Assert.Equal(proposal.Id, result.ProposalId);
        Assert.Equal(1120m, result.TotalAmount);
        Assert.StartsWith("EXP-", result.ExpenseNumber);

        var expense = Assert.Single(financeDb.ExpenseEntries);
        Assert.Equal(result.ExpenseEntryId, expense.Id);
        Assert.Equal(ExpenseStatus.PendingApproval, expense.Status);
        Assert.Null(expense.JournalEntryId);
        Assert.Null(expense.ApprovedBy);
        Assert.Contains($"DocIntelProposal:{proposal.Id}", expense.Remarks);
        Assert.Equal(doc.StoragePath, expense.AttachmentPath);

        // Zero JournalEntry rows created (no auto-posting)
        Assert.Empty(financeDb.JournalEntries);
        Assert.Empty(financeDb.JournalEntryLines);

        // Proposal marked executed with Finance link
        Assert.Equal(ProposalStatus.Executed, proposal.Status);
        Assert.Equal("Finance.ExpenseEntry", proposal.TargetModule);
        Assert.Equal(expense.Id, proposal.TargetEntityId);

        // Duplicate handoff is rejected
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.HandOffExpenseProposalAsync(proposal.Id, "Cashier"));

        Assert.Single(financeDb.ExpenseEntries);
        Assert.Empty(financeDb.JournalEntries);
    }

    [Fact]
    public async Task HandOffExpenseProposalAsync_WhenSecondSaveFailsThenRetried_ReconcilesProposalWithoutDuplicateExpense()
    {
        var innerDocDb = new FakeDocIntelDbContext();
        var docDb = new FailingOnceDocIntelDbContext(innerDocDb);
        var financeDb = new FakeFinanceDbContext();
        var expenseAcct = ChartOfAccount.Create("5100", "Utilities & Rent", AccountType.Expense, NormalBalance.Debit);
        financeDb.ChartOfAccounts.Add(expenseAcct);

        var doc = CreateSampleDocument();
        innerDocDb.Documents.Add(doc);

        var proposal = DocumentProposal.Create(doc.Id, Guid.NewGuid(), DocumentType.ExpenseBill, CreateExpensePayloadJson(), 0.94m);
        proposal.Approve("Dr. Rao", FixedNow);
        innerDocDb.DocumentProposals.Add(proposal);

        var service = new DocumentProposalHandoffService(docDb, financeDb, new AlwaysEnabledModuleToggleService(), new FakeCurrentUser("cashier-id", "Cashier"), new FixedTimeProvider(FixedNow));

        // First attempt: Finance save succeeds, DocIntel save fails
        await Assert.ThrowsAsync<IOException>(() =>
            service.HandOffExpenseProposalAsync(proposal.Id, "Cashier"));

        var existingExpense = Assert.Single(financeDb.ExpenseEntries);

        // Simulate a fresh request scope (DocIntel DB still has the proposal in Approved state because SaveChangesAsync failed)
        var retryDocDb = new FakeDocIntelDbContext();
        retryDocDb.Documents.Add(doc);
        var persistedProposal = DocumentProposal.Create(doc.Id, proposal.OcrRunId, DocumentType.ExpenseBill, CreateExpensePayloadJson(), 0.94m);
        typeof(DocumentProposal).GetProperty(nameof(DocumentProposal.Id))!.SetValue(persistedProposal, proposal.Id);
        persistedProposal.Approve("Dr. Rao", FixedNow);
        retryDocDb.DocumentProposals.Add(persistedProposal);

        var retryService = new DocumentProposalHandoffService(retryDocDb, financeDb, new AlwaysEnabledModuleToggleService(), new FakeCurrentUser("cashier-id", "Cashier"), new FixedTimeProvider(FixedNow));

        // Retry: reconciles proposal to Executed pointing to existing expense, without creating a duplicate
        var retryResult = await retryService.HandOffExpenseProposalAsync(persistedProposal.Id, "Cashier");

        Assert.Equal(existingExpense.Id, retryResult.ExpenseEntryId);
        Assert.Equal(existingExpense.ExpenseNumber, retryResult.ExpenseNumber);
        Assert.Single(financeDb.ExpenseEntries);
        Assert.Empty(financeDb.JournalEntries);
        Assert.Equal(ProposalStatus.Executed, persistedProposal.Status);
        Assert.Equal("Finance.ExpenseEntry", persistedProposal.TargetModule);
        Assert.Equal(existingExpense.Id, persistedProposal.TargetEntityId);
    }

    [Fact]
    public async Task HandOffExpenseProposalAsync_WhenProposalMissingOrEmptyId_ThrowsBeforeWrites()
    {
        var (_, financeDb, service) = CreateHarness();

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.HandOffExpenseProposalAsync(Guid.Empty, "Cashier"));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.HandOffExpenseProposalAsync(Guid.NewGuid(), "Cashier"));

        Assert.Empty(financeDb.ExpenseEntries);
        Assert.Empty(financeDb.JournalEntries);
    }

    private static (FakeDocIntelDbContext DocDb, FakeFinanceDbContext FinanceDb, DocumentProposalHandoffService Service) CreateHarness()
    {
        var docDb = new FakeDocIntelDbContext();
        var financeDb = new FakeFinanceDbContext();
        var expenseAcct = ChartOfAccount.Create("5100", "Utilities & Rent", AccountType.Expense, NormalBalance.Debit);
        financeDb.ChartOfAccounts.Add(expenseAcct);

        var service = new DocumentProposalHandoffService(docDb, financeDb, new AlwaysEnabledModuleToggleService(), new FakeCurrentUser("cashier-id", "Cashier"), new FixedTimeProvider(FixedNow));
        return (docDb, financeDb, service);
    }

    private static DocIntelDocument CreateSampleDocument() =>
        DocIntelDocument.Create(
            documentCode: "DOC-20261225-0001",
            documentType: DocumentType.ExpenseBill,
            originalFileName: "power-bill.pdf",
            contentType: "application/pdf",
            fileSizeBytes: 2048,
            storagePath: "docintel/2026/12/power-bill.pdf",
            sha256Hash: "abcdef1234567890abcdef1234567890abcdef1234567890abcdef1234567890",
            uploadedBy: "cashier",
            uploadedAt: FixedNow);

    private static string CreateExpensePayloadJson()
    {
        var payload = new ExpenseProposalPayload(
            VendorName: new ExtractedField<string?>("VendorName", "TSSPDCL", "TSSPDCL", 0.95m, "b1", FieldValidationStatus.Valid),
            BillNumber: new ExtractedField<string?>("BillNumber", "EL-889", "EL-889", 0.95m, "b2", FieldValidationStatus.Valid),
            BillDate: new ExtractedField<DateOnly?>("BillDate", "2026-12-20", new DateOnly(2026, 12, 20), 0.95m, "b3", FieldValidationStatus.Valid),
            SuggestedExpenseAccountCode: new ExtractedField<string?>("SuggestedExpenseAccountCode", null, "5100", 0.85m, null, FieldValidationStatus.Valid),
            GstTreatmentCandidate: new ExtractedField<GstTreatment?>("GstTreatmentCandidate", null, GstTreatment.EligibleItc, 0.90m, null, FieldValidationStatus.Valid),
            SupplierGstin: new ExtractedField<string?>("SupplierGstin", "36AABCU9603R1ZM", "36AABCU9603R1ZM", 0.90m, "b4", FieldValidationStatus.Valid),
            TaxableAmount: new ExtractedField<decimal?>("TaxableAmount", "1000", 1000m, 0.95m, "b5", FieldValidationStatus.Valid),
            GstRatePercent: new ExtractedField<decimal?>("GstRatePercent", "12", 12m, 0.90m, "b6", FieldValidationStatus.Valid),
            CgstAmount: new ExtractedField<decimal?>("CgstAmount", "60", 60m, 0.90m, "b7", FieldValidationStatus.Valid),
            SgstAmount: new ExtractedField<decimal?>("SgstAmount", "60", 60m, 0.90m, "b8", FieldValidationStatus.Valid),
            IgstAmount: ExtractedField<decimal?>.Missing("IgstAmount"),
            TotalAmount: new ExtractedField<decimal?>("TotalAmount", "1120", 1120m, 0.95m, "b9", FieldValidationStatus.Valid),
            PaymentModeCandidate: new ExtractedField<ExpensePaymentMode?>("PaymentModeCandidate", null, ExpensePaymentMode.Upi, 0.85m, null, FieldValidationStatus.Valid),
            TaxMode: new ExtractedField<string?>("TaxMode", null, "IntraState", 0.85m, null, FieldValidationStatus.Valid),
            DuplicateKey: null);

        return JsonSerializer.Serialize(payload, JsonOptions);
    }

    private sealed class FailingOnceDocIntelDbContext(IDocIntelDbContext inner) : IDocIntelDbContext
    {
        private bool _shouldFail = true;

        public DbSet<DocIntelDocument> Documents => inner.Documents;
        public DbSet<OcrRun> OcrRuns => inner.OcrRuns;
        public DbSet<OcrTextBlock> OcrTextBlocks => inner.OcrTextBlocks;
        public DbSet<DocumentProposal> DocumentProposals => inner.DocumentProposals;
        public DbSet<FieldCorrection> FieldCorrections => inner.FieldCorrections;
        public DbSet<EvidenceManifest> EvidenceManifests => inner.EvidenceManifests;

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            if (_shouldFail)
            {
                _shouldFail = false;
                throw new IOException("Simulated DocIntel DB transient failure.");
            }

            return inner.SaveChangesAsync(cancellationToken);
        }
    }

    private sealed class AlwaysEnabledModuleToggleService : IModuleToggleService
    {
        public Task<bool> IsEnabledAsync(string moduleKey, CancellationToken ct = default) => Task.FromResult(true);
        public Task EnsureEnabledAsync(string moduleKey, CancellationToken ct = default) => Task.CompletedTask;
        public Task<ModuleToggleDto> SetEnabledAsync(SetModuleToggleRequest request, CancellationToken ct = default)
            => throw new NotSupportedException();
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

        public override Microsoft.EntityFrameworkCore.Metadata.IEntityType EntityType => null!;

        public override Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry<TEntity> Add(TEntity entity)
        {
            _data.Add(entity);
            return null!;
        }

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
