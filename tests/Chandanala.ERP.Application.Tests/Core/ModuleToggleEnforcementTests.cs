using System.Text;
using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Application.Abstractions.Security;
using Chandanala.ERP.Application.AiFabric;
using Chandanala.ERP.Application.Core.ModuleToggles;
using Chandanala.ERP.Application.DocIntel;
using Chandanala.ERP.Application.DocIntel.Services;
using Chandanala.ERP.Domain.AiFabric.Entities;
using Chandanala.ERP.Domain.Core;
using Chandanala.ERP.Domain.DocIntel.Entities;
using Chandanala.ERP.Domain.DocIntel.Enums;
using Chandanala.ERP.Domain.Finance.Entities;
using Microsoft.EntityFrameworkCore;

namespace Chandanala.ERP.Application.Tests.Core;

public sealed class ModuleToggleEnforcementTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 27, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task TokenBudgetGuard_WhenD9OptionalAiDisabled_ThrowsInvalidOperationException()
    {
        var toggles = new FakeToggleService(aiEnabled: false, docIntelEnabled: false);
        var guard = new TokenBudgetGuard(new FakeAiDbContext(), toggles, new FixedTime(FixedNow));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            guard.EvaluateAsync(new TokenBudgetRequest("tenant-1", "user-1", "DocIntel", 100, 0.01m)));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task DocIntelServices_WhenEitherToggleDisabled_ThrowInvalidOperationException(
        bool aiEnabled,
        bool docIntelEnabled)
    {
        var toggles = new FakeToggleService(aiEnabled, docIntelEnabled);
        var handoff = new DocumentProposalHandoffService(new EmptyDocIntelDbContext(), new EmptyFinanceDbContext(), toggles, new TestCurrentUser(), new FixedTime(FixedNow));
        var ingestion = new DocumentIngestionService(new EmptyDocIntelDbContext(), new NoOpStorage(), toggles, new FixedTime(FixedNow));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handoff.HandOffExpenseProposalAsync(Guid.NewGuid(), "operator"));

        await using var stream = new MemoryStream(Encoding.UTF8.GetBytes("sample"));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            ingestion.IngestAsync(new DocumentIngestionRequest(
                stream, "bill.pdf", "application/pdf", DocumentType.ExpenseBill, "operator")));
    }

    private sealed class FakeToggleService(bool aiEnabled, bool docIntelEnabled) : IModuleToggleService
    {
        public Task<bool> IsEnabledAsync(string moduleKey, CancellationToken ct = default) => Task.FromResult(moduleKey switch
        {
            ModuleToggleCatalog.D9OptionalAI => aiEnabled,
            ModuleToggleCatalog.DocIntel => docIntelEnabled,
            _ => false
        });

        public async Task EnsureEnabledAsync(string moduleKey, CancellationToken ct = default)
        {
            if (!await IsEnabledAsync(moduleKey, ct))
                throw new InvalidOperationException($"Module '{moduleKey}' is disabled.");
        }

        public Task<ModuleToggleDto> SetEnabledAsync(SetModuleToggleRequest request, CancellationToken ct = default)
            => throw new NotSupportedException();
    }

    private sealed class FixedTime(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private sealed class TestCurrentUser : ICurrentUserService
    {
        public string? UserId => "user-test-1";
        public string? UserName => "test-operator";
        public IReadOnlyCollection<string> Roles => Array.Empty<string>();
        public bool IsAuthenticated => true;
        public bool HasRole(string role) => false;
    }

    private sealed class FakeAiDbContext : IAiFabricDbContext
    {
        public DbSet<AiUsageRecord> UsageRecords => throw new NotSupportedException();
        public DbSet<AiBudgetPolicy> BudgetPolicies => throw new NotSupportedException();
        public DbSet<AiModelRegistryEntry> ModelRegistry => throw new NotSupportedException();
        public DbSet<AiPromptTemplate> PromptTemplates => throw new NotSupportedException();
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class EmptyDocIntelDbContext : IDocIntelDbContext
    {
        public DbSet<DocIntelDocument> Documents => throw new NotSupportedException();
        public DbSet<OcrRun> OcrRuns => throw new NotSupportedException();
        public DbSet<OcrTextBlock> OcrTextBlocks => throw new NotSupportedException();
        public DbSet<DocumentProposal> DocumentProposals => throw new NotSupportedException();
        public DbSet<FieldCorrection> FieldCorrections => throw new NotSupportedException();
        public DbSet<EvidenceManifest> EvidenceManifests => throw new NotSupportedException();
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class EmptyFinanceDbContext : IFinanceDbContext
    {
        public DbSet<ChartOfAccount> ChartOfAccounts => throw new NotSupportedException();
        public DbSet<FinancialPeriod> FinancialPeriods => throw new NotSupportedException();
        public DbSet<VoucherSequence> VoucherSequences => throw new NotSupportedException();
        public DbSet<JournalEntry> JournalEntries => throw new NotSupportedException();
        public DbSet<JournalEntryLine> JournalEntryLines => throw new NotSupportedException();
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
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class NoOpStorage : IDocumentStorageService
    {
        public Task<StoredDocumentInfo> SaveAsync(Stream content, string originalFileName, string contentType, CancellationToken ct = default)
            => throw new NotSupportedException();

        public Task<Stream> OpenReadAsync(string storagePath, CancellationToken ct = default)
            => throw new NotSupportedException();

        public Task DeleteAsync(string storagePath, CancellationToken ct = default)
            => throw new NotSupportedException();
    }
}
