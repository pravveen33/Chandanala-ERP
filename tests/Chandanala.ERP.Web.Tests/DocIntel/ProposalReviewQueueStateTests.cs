using System.Linq.Expressions;
using System.Text.Json;
using Chandanala.ERP.Application.DocIntel;
using Chandanala.ERP.Application.DocIntel.Models;
using Chandanala.ERP.Domain.DocIntel.Entities;
using Chandanala.ERP.Domain.DocIntel.Enums;
using Chandanala.ERP.Domain.Finance.Enums;
using Chandanala.ERP.Web.Components.Pages.DocIntel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;

namespace Chandanala.ERP.Web.Tests.DocIntel;

public sealed class ProposalReviewQueueStateTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task LoadAndSelectTab_FiltersProposalsByStatus_AndExposesShaPrefixAndConflictFlags()
    {
        var db = new FakeDocIntelDbContext();
        var doc = DocIntelDocument.Create(
            documentCode: "DOC-20261225-0001",
            documentType: DocumentType.ExpenseBill,
            originalFileName: "bill-001.pdf",
            contentType: "application/pdf",
            fileSizeBytes: 1024,
            storagePath: "/tmp/bill-001.pdf",
            sha256Hash: "abcdef1234567890abcdef1234567890abcdef1234567890abcdef1234567890",
            uploadedBy: "cashier",
            uploadedAt: DateTimeOffset.UtcNow);
        db.Documents.Add(doc);

        var expensePayload = new ExpenseProposalPayload(
            VendorName: new ExtractedField<string?>("VendorName", "ABC Pharma", "ABC Pharma", 0.95m, "b1", FieldValidationStatus.Valid),
            BillNumber: new ExtractedField<string?>("BillNumber", "INV-101", "INV-101", 0.95m, "b2", FieldValidationStatus.Valid),
            BillDate: new ExtractedField<DateOnly?>("BillDate", "32/13/2026", null, 0.40m, "b3", FieldValidationStatus.Invalid),
            SuggestedExpenseAccountCode: new ExtractedField<string?>("SuggestedExpenseAccountCode", null, "5100", 0.80m, null, FieldValidationStatus.Valid),
            GstTreatmentCandidate: new ExtractedField<GstTreatment?>("GstTreatmentCandidate", null, GstTreatment.EligibleItc, 0.85m, null, FieldValidationStatus.Valid),
            SupplierGstin: new ExtractedField<string?>("SupplierGstin", "36AABCU9603R1ZM", "36AABCU9603R1ZM", 0.90m, "b4", FieldValidationStatus.Valid),
            TaxableAmount: new ExtractedField<decimal?>("TaxableAmount", "1000", 1000m, 0.90m, "b5", FieldValidationStatus.Valid),
            GstRatePercent: new ExtractedField<decimal?>("GstRatePercent", "12", 12m, 0.90m, "b6", FieldValidationStatus.Valid),
            CgstAmount: new ExtractedField<decimal?>("CgstAmount", "60", 60m, 0.90m, "b7", FieldValidationStatus.Valid),
            SgstAmount: new ExtractedField<decimal?>("SgstAmount", "60", 60m, 0.90m, "b8", FieldValidationStatus.Valid),
            IgstAmount: ExtractedField<decimal?>.Missing("IgstAmount"),
            TotalAmount: new ExtractedField<decimal?>("TotalAmount", "1200", 1200m, 0.70m, "b9", FieldValidationStatus.Conflict),
            PaymentModeCandidate: new ExtractedField<ExpensePaymentMode?>("PaymentModeCandidate", null, ExpensePaymentMode.Cash, 0.80m, null, FieldValidationStatus.Valid),
            TaxMode: new ExtractedField<string?>("TaxMode", null, "IntraState", 0.80m, null, FieldValidationStatus.Valid),
            DuplicateKey: null);

        var draft = DocumentProposal.Create(doc.Id, Guid.NewGuid(), DocumentType.ExpenseBill, JsonSerializer.Serialize(expensePayload, JsonOptions), 0.82m);
        var approved = DocumentProposal.Create(doc.Id, Guid.NewGuid(), DocumentType.ExpenseBill, JsonSerializer.Serialize(expensePayload, JsonOptions), 0.90m);
        approved.Approve("pharmacist", DateTimeOffset.UtcNow);
        var rejected = DocumentProposal.Create(doc.Id, Guid.NewGuid(), DocumentType.ChitReceipt, "{}", 0.50m);
        rejected.Reject("pharmacist", "Blurry scan", DateTimeOffset.UtcNow);

        db.DocumentProposals.Add(draft);
        db.DocumentProposals.Add(approved);
        db.DocumentProposals.Add(rejected);

        var state = new ProposalReviewQueueState();
        await state.LoadAsync(db);

        Assert.Equal(1, state.DraftCount);
        Assert.Equal(1, state.ApprovedCount);
        Assert.Equal(1, state.RejectedCount);
        Assert.Equal(3, state.AllItems.Count);

        Assert.Single(state.FilteredItems);
        var draftItem = state.FilteredItems[0];
        Assert.Equal("abcdef123456", draftItem.Sha256Prefix);
        Assert.Equal(ProposalCategory.Expense, draftItem.Summary.Category);
        Assert.Contains(draftItem.Summary.ConflictFlags, f => f.Category == "Date" && f.FieldName == "BillDate");
        Assert.Contains(draftItem.Summary.ConflictFlags, f => f.Category == "Amount" && f.FieldName == "TotalAmount");

        state.SelectTab(ProposalQueueTab.Approved);
        Assert.Single(state.FilteredItems);
        Assert.Equal(ProposalStatus.Approved, state.FilteredItems[0].Proposal.Status);

        state.SelectTab(ProposalQueueTab.Rejected);
        Assert.Single(state.FilteredItems);
        Assert.Equal(ProposalStatus.Rejected, state.FilteredItems[0].Proposal.Status);

        state.SelectTab(ProposalQueueTab.All);
        Assert.Equal(3, state.FilteredItems.Count);
    }

    [Fact]
    public async Task ApproveAsync_RequiresReviewerName_AndUpdatesStatusWithoutAutoPosting()
    {
        var db = new FakeDocIntelDbContext();
        var proposal = DocumentProposal.Create(Guid.NewGuid(), Guid.NewGuid(), DocumentType.ExpenseBill, "{}", 0.88m);
        db.DocumentProposals.Add(proposal);

        var state = new ProposalReviewQueueState();
        var now = new DateTimeOffset(2026, 12, 25, 10, 0, 0, TimeSpan.Zero);
        var clock = new FixedTimeProvider(now);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            state.ApproveAsync(db, proposal.Id, "   ", clock));

        Assert.Equal(ProposalStatus.DraftProposal, proposal.Status);
        Assert.Equal(0, db.SaveChangesCalls);

        var updated = await state.ApproveAsync(db, proposal.Id, "Dr. Rao", clock);

        Assert.Equal(ProposalStatus.Approved, updated.Status);
        Assert.Equal("Dr. Rao", updated.ReviewedBy);
        Assert.Equal(now, updated.ReviewedAt);
        Assert.Null(updated.ExecutedAt);
        Assert.Null(updated.TargetEntityId);
        Assert.Null(updated.TargetModule);
        Assert.Equal(1, db.SaveChangesCalls);
    }

    [Fact]
    public async Task RejectAsync_RequiresReviewerNote_AndPreventsReReviewAfterFinalDecision()
    {
        var db = new FakeDocIntelDbContext();
        var proposal = DocumentProposal.Create(Guid.NewGuid(), Guid.NewGuid(), DocumentType.ChitReceipt, "{}", 0.75m);
        db.DocumentProposals.Add(proposal);

        var state = new ProposalReviewQueueState();
        var now = new DateTimeOffset(2026, 12, 25, 10, 5, 0, TimeSpan.Zero);
        var clock = new FixedTimeProvider(now);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            state.RejectAsync(db, proposal.Id, "Dr. Rao", "", clock));

        Assert.Equal(ProposalStatus.DraftProposal, proposal.Status);
        Assert.Equal(0, db.SaveChangesCalls);

        var updated = await state.RejectAsync(db, proposal.Id, "Dr. Rao", "GSTIN mismatch with supplier master", clock);

        Assert.Equal(ProposalStatus.Rejected, updated.Status);
        Assert.Equal("Dr. Rao", updated.ReviewedBy);
        Assert.Equal("GSTIN mismatch with supplier master", updated.RejectionReason);
        Assert.Equal(1, db.SaveChangesCalls);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            state.ApproveAsync(db, proposal.Id, "Dr. Rao", clock));
    }

    [Fact]
    public async Task CanSendToExpenseQueue_IsTrueOnlyForApprovedNonExecutedExpenseProposals()
    {
        var db = new FakeDocIntelDbContext();
        var draftExpense = DocumentProposal.Create(Guid.NewGuid(), Guid.NewGuid(), DocumentType.ExpenseBill, "{}", 0.9m);
        var approvedExpense = DocumentProposal.Create(Guid.NewGuid(), Guid.NewGuid(), DocumentType.ExpenseBill, "{}", 0.9m);
        approvedExpense.Approve("Dr. Rao", DateTimeOffset.UtcNow);
        var rejectedExpense = DocumentProposal.Create(Guid.NewGuid(), Guid.NewGuid(), DocumentType.ExpenseBill, "{}", 0.9m);
        rejectedExpense.Reject("Dr. Rao", "Invalid", DateTimeOffset.UtcNow);
        var approvedCommitment = DocumentProposal.Create(Guid.NewGuid(), Guid.NewGuid(), DocumentType.ChitReceipt, "{}", 0.9m);
        approvedCommitment.Approve("Dr. Rao", DateTimeOffset.UtcNow);

        db.DocumentProposals.Add(draftExpense);
        db.DocumentProposals.Add(approvedExpense);
        db.DocumentProposals.Add(rejectedExpense);
        db.DocumentProposals.Add(approvedCommitment);

        var state = new ProposalReviewQueueState();
        await state.LoadAsync(db);

        Assert.False(ProposalReviewQueueState.CanSendToExpenseQueue(state.AllItems.Single(x => x.Proposal.Id == draftExpense.Id)));
        Assert.True(ProposalReviewQueueState.CanSendToExpenseQueue(state.AllItems.Single(x => x.Proposal.Id == approvedExpense.Id)));
        Assert.False(ProposalReviewQueueState.CanSendToExpenseQueue(state.AllItems.Single(x => x.Proposal.Id == rejectedExpense.Id)));
        Assert.False(ProposalReviewQueueState.CanSendToExpenseQueue(state.AllItems.Single(x => x.Proposal.Id == approvedCommitment.Id)));

        approvedExpense.MarkExecuted("Finance.ExpenseEntry", Guid.NewGuid(), DateTimeOffset.UtcNow);
        await state.LoadAsync(db);
        Assert.False(ProposalReviewQueueState.CanSendToExpenseQueue(state.AllItems.Single(x => x.Proposal.Id == approvedExpense.Id)));
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private sealed class FakeDocIntelDbContext : IDocIntelDbContext
    {
        public DbSet<DocIntelDocument> Documents { get; } = new InMemoryDbSet<DocIntelDocument>();
        public DbSet<OcrRun> OcrRuns { get; } = new InMemoryDbSet<OcrRun>();
        public DbSet<OcrTextBlock> OcrTextBlocks { get; } = new InMemoryDbSet<OcrTextBlock>();
        public DbSet<DocumentProposal> DocumentProposals { get; } = new InMemoryDbSet<DocumentProposal>();
        public DbSet<FieldCorrection> FieldCorrections { get; } = new InMemoryDbSet<FieldCorrection>();
        public DbSet<EvidenceManifest> EvidenceManifests { get; } = new InMemoryDbSet<EvidenceManifest>();

        public int SaveChangesCalls { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveChangesCalls++;
            return Task.FromResult(1);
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
}
