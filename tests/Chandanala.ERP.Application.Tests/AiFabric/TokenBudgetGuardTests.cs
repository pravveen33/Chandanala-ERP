using System.Linq.Expressions;
using Chandanala.ERP.Application.AiFabric;
using Chandanala.ERP.Application.Core.ModuleToggles;
using Chandanala.ERP.Domain.AiFabric.Entities;
using Chandanala.ERP.Domain.AiFabric.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;

namespace Chandanala.ERP.Application.Tests.AiFabric;

public sealed class TokenBudgetGuardTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 25, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task EvaluateAsync_AllowsWithinBudgetWithoutAlert()
    {
        var db = new FakeAiFabricDbContext();
        db.BudgetPolicies.Add(AiBudgetPolicy.Create(
            AiBudgetScope.Daily,
            "tenant-1",
            maxTokens: 10_000,
            maxCostUsd: 1m,
            maxRetries: 2,
            alertThresholdPct: 80,
            actionOnExceed: AiBudgetAction.Block));

        var guard = new TokenBudgetGuard(db, new AlwaysEnabledModuleToggleService(), new FixedAiTimeProvider(FixedNow));

        var decision = await guard.EvaluateAsync(new TokenBudgetRequest(
            "tenant-1", "user-1", "DocIntel", EstimatedTokens: 2_000, EstimatedCostUsd: 0.05m));

        Assert.True(decision.Allowed);
        Assert.False(decision.AlertTriggered);
        Assert.False(decision.DowngradeSuggested);
        Assert.False(decision.Blocked);
    }

    [Fact]
    public async Task EvaluateAsync_TriggersAlertAtThreshold()
    {
        var db = new FakeAiFabricDbContext();
        db.BudgetPolicies.Add(AiBudgetPolicy.Create(
            AiBudgetScope.Daily,
            "tenant-1",
            maxTokens: 10_000,
            maxCostUsd: 1m,
            maxRetries: 2,
            alertThresholdPct: 80,
            actionOnExceed: AiBudgetAction.Block));

        db.UsageRecords.Add(AiUsageRecord.Create(
            "corr-1", "tenant-1", "user-1", "DocIntel", "Extract", "Gemini", "gemini-3.5-flash-lite",
            inputTokens: 5_000, cachedInputTokens: 0, outputTokens: 1_500, reasoningTokens: 0,
            retryAttempt: 0, estimatedCostUsd: 0.10m, estimatedCostInr: 8.5m, latencyMs: 120,
            AiCacheStatus.Miss, AiUsageStatus.Succeeded, FixedNow));

        var guard = new TokenBudgetGuard(db, new AlwaysEnabledModuleToggleService(), new FixedAiTimeProvider(FixedNow));

        var decision = await guard.EvaluateAsync(new TokenBudgetRequest(
            "tenant-1", "user-1", "DocIntel", EstimatedTokens: 1_500, EstimatedCostUsd: 0.02m));

        Assert.True(decision.Allowed);
        Assert.True(decision.AlertTriggered);
        Assert.False(decision.Blocked);
    }

    [Fact]
    public async Task EvaluateAsync_BlocksWhenMaxTokensExceededUnderBlockAction()
    {
        var db = new FakeAiFabricDbContext();
        db.BudgetPolicies.Add(AiBudgetPolicy.Create(
            AiBudgetScope.Daily,
            "tenant-1",
            maxTokens: 5_000,
            maxCostUsd: 1m,
            maxRetries: 2,
            alertThresholdPct: 80,
            actionOnExceed: AiBudgetAction.Block));

        db.UsageRecords.Add(AiUsageRecord.Create(
            "corr-1", "tenant-1", "user-1", "DocIntel", "Extract", "Gemini", "gemini-3.5-flash-lite",
            inputTokens: 4_000, cachedInputTokens: 0, outputTokens: 500, reasoningTokens: 0,
            retryAttempt: 0, estimatedCostUsd: 0.10m, estimatedCostInr: 8.5m, latencyMs: 120,
            AiCacheStatus.Miss, AiUsageStatus.Succeeded, FixedNow));

        var guard = new TokenBudgetGuard(db, new AlwaysEnabledModuleToggleService(), new FixedAiTimeProvider(FixedNow));

        var decision = await guard.EvaluateAsync(new TokenBudgetRequest(
            "tenant-1", "user-1", "DocIntel", EstimatedTokens: 1_000, EstimatedCostUsd: 0.01m));

        Assert.False(decision.Allowed);
        Assert.True(decision.Blocked);
        Assert.True(decision.AlertTriggered);
    }

    [Fact]
    public async Task EvaluateAsync_BlocksWhenMaxRetriesExceededUnderBlockAction()
    {
        var db = new FakeAiFabricDbContext();
        db.BudgetPolicies.Add(AiBudgetPolicy.Create(
            AiBudgetScope.Request,
            "DocIntel",
            maxTokens: 100_000,
            maxCostUsd: 10m,
            maxRetries: 1,
            alertThresholdPct: 80,
            actionOnExceed: AiBudgetAction.Block));

        var guard = new TokenBudgetGuard(db, new AlwaysEnabledModuleToggleService(), new FixedAiTimeProvider(FixedNow));

        var decision = await guard.EvaluateAsync(new TokenBudgetRequest(
            "tenant-1", "user-1", "DocIntel", EstimatedTokens: 500, EstimatedCostUsd: 0.01m, RetryAttempt: 2));

        Assert.False(decision.Allowed);
        Assert.True(decision.Blocked);
    }

    [Fact]
    public async Task EvaluateAsync_SuggestsDowngradeUnderDowngradeModelAction()
    {
        var db = new FakeAiFabricDbContext();
        db.BudgetPolicies.Add(AiBudgetPolicy.Create(
            AiBudgetScope.Module,
            "DocIntel",
            maxTokens: 2_000,
            maxCostUsd: 1m,
            maxRetries: 2,
            alertThresholdPct: 80,
            actionOnExceed: AiBudgetAction.DowngradeModel));

        var guard = new TokenBudgetGuard(db, new AlwaysEnabledModuleToggleService(), new FixedAiTimeProvider(FixedNow));

        var decision = await guard.EvaluateAsync(new TokenBudgetRequest(
            "tenant-1", "user-1", "DocIntel", EstimatedTokens: 2_500, EstimatedCostUsd: 0.05m));

        Assert.True(decision.Allowed);
        Assert.True(decision.DowngradeSuggested);
        Assert.True(decision.AlertTriggered);
        Assert.False(decision.Blocked);
    }

    private sealed class AlwaysEnabledModuleToggleService : IModuleToggleService
    {
        public Task<bool> IsEnabledAsync(string moduleKey, CancellationToken ct = default) => Task.FromResult(true);
        public Task EnsureEnabledAsync(string moduleKey, CancellationToken ct = default) => Task.CompletedTask;
        public Task<ModuleToggleDto> SetEnabledAsync(SetModuleToggleRequest request, CancellationToken ct = default)
            => throw new NotSupportedException();
    }

    private sealed class FixedAiTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private sealed class FakeAiFabricDbContext : IAiFabricDbContext
    {
        public DbSet<AiUsageRecord> UsageRecords { get; } = new InMemoryDbSet<AiUsageRecord>();
        public DbSet<AiModelRegistryEntry> ModelRegistry { get; } = new InMemoryDbSet<AiModelRegistryEntry>();
        public DbSet<AiBudgetPolicy> BudgetPolicies { get; } = new InMemoryDbSet<AiBudgetPolicy>();
        public DbSet<AiPromptTemplate> PromptTemplates { get; } = new InMemoryDbSet<AiPromptTemplate>();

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
