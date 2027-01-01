using System.Collections;
using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using Chandanala.ERP.Application.Abstractions.Services;
using Chandanala.ERP.Infrastructure.Persistence.Tenancy;
using Xunit;

namespace Chandanala.ERP.Infrastructure.Tests.Persistence.Tenancy;

public sealed class TenantSessionDbConnectionInterceptorTests
{
    [Fact]
    public void ConnectionOpened_WhenTenantIsActive_SetsAppTenantId()
    {
        var tenantId = Guid.Parse("2f8f4566-e162-45e5-a6ec-59f6d39dab3f");
        var tenantContext = new TenantContext();
        tenantContext.SetTenant(tenantId);

        var interceptor = new AlwaysApplyTenantInterceptor(tenantContext);
        using var connection = new RecordingDbConnection(ConnectionState.Open);

        interceptor.ConnectionOpened(connection, null!);

        var recorded = Assert.Single(connection.ExecutedCommands);
        Assert.Equal(TenantSessionDbConnectionInterceptor.SetTenantConfigSql, recorded.CommandText);
        Assert.Equal(tenantId.ToString("D"), recorded.Parameters[TenantSessionDbConnectionInterceptor.TenantIdParameterName]);
    }

    [Fact]
    public async Task ConnectionOpenedAsync_WhenTenantIsActive_SetsAppTenantId()
    {
        var tenantId = Guid.Parse("2f8f4566-e162-45e5-a6ec-59f6d39dab3f");
        var tenantContext = new TenantContext();
        tenantContext.SetTenant(tenantId);

        var interceptor = new AlwaysApplyTenantInterceptor(tenantContext);
        using var connection = new RecordingDbConnection(ConnectionState.Open);

        await interceptor.ConnectionOpenedAsync(connection, null!, CancellationToken.None);

        var recorded = Assert.Single(connection.ExecutedCommands);
        Assert.Equal(TenantSessionDbConnectionInterceptor.SetTenantConfigSql, recorded.CommandText);
        Assert.Equal(tenantId.ToString("D"), recorded.Parameters[TenantSessionDbConnectionInterceptor.TenantIdParameterName]);
    }

    [Fact]
    public void ConnectionOpened_WhenNoTenantIsBound_ResetsAppTenantIdToEmptyString()
    {
        var tenantContext = new TenantContext(); // default null (fail-closed)
        var interceptor = new AlwaysApplyTenantInterceptor(tenantContext);
        using var connection = new RecordingDbConnection(ConnectionState.Open);

        interceptor.ConnectionOpened(connection, null!);

        var recorded = Assert.Single(connection.ExecutedCommands);
        Assert.Equal(TenantSessionDbConnectionInterceptor.SetTenantConfigSql, recorded.CommandText);
        Assert.Equal(string.Empty, recorded.Parameters[TenantSessionDbConnectionInterceptor.TenantIdParameterName]);
    }

    [Fact]
    public async Task ConnectionOpenedAsync_AcrossReusedConnection_NeverLeaksPreviousTenant()
    {
        var tenantA = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var tenantB = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var tenantContext = new TenantContext();
        var interceptor = new AlwaysApplyTenantInterceptor(tenantContext);
        using var connection = new RecordingDbConnection(ConnectionState.Open);

        // Request 1: Tenant A
        tenantContext.SetTenant(tenantA);
        await interceptor.ConnectionOpenedAsync(connection, null!, CancellationToken.None);

        // Request 2: No tenant bound (must explicitly reset to empty string)
        tenantContext.Clear();
        await interceptor.ConnectionOpenedAsync(connection, null!, CancellationToken.None);

        // Request 3: Tenant B
        tenantContext.SetTenant(tenantB);
        await interceptor.ConnectionOpenedAsync(connection, null!, CancellationToken.None);

        Assert.Equal(3, connection.ExecutedCommands.Count);
        Assert.Equal(
            [tenantA.ToString("D"), string.Empty, tenantB.ToString("D")],
            connection.ExecutedCommands.Select(c =>
                c.Parameters[TenantSessionDbConnectionInterceptor.TenantIdParameterName]));
    }

    [Fact]
    public void ConnectionOpened_WhenConnectionIsClosed_DoesNotExecuteCommand()
    {
        var tenantContext = new TenantContext();
        tenantContext.SetTenant(Guid.NewGuid());

        var interceptor = new AlwaysApplyTenantInterceptor(tenantContext);
        using var connection = new RecordingDbConnection(ConnectionState.Closed);

        interceptor.ConnectionOpened(connection, null!);

        Assert.Empty(connection.ExecutedCommands);
    }

    [Fact]
    public void ConnectionOpened_DefaultInterceptor_SkipsNonNpgsqlConnection()
    {
        var tenantContext = new TenantContext();
        tenantContext.SetTenant(Guid.NewGuid());

        var interceptor = new TenantSessionDbConnectionInterceptor(tenantContext);
        using var connection = new RecordingDbConnection(ConnectionState.Open);

        interceptor.ConnectionOpened(connection, null!);

        Assert.Empty(connection.ExecutedCommands);
    }

    [Fact]
    public void TenantContext_SetTenant_WithEmptyGuid_ThrowsArgumentException()
    {
        var tenantContext = new TenantContext();
        Assert.Throws<ArgumentException>(() => tenantContext.SetTenant(Guid.Empty));
    }

    [Fact]
    public void FormatTenantConfigValue_HandlesNullEmptyAndValidGuids()
    {
        var id = Guid.Parse("2f8f4566-e162-45e5-a6ec-59f6d39dab3f");

        Assert.Equal(string.Empty, TenantSessionDbConnectionInterceptor.FormatTenantConfigValue(null));
        Assert.Equal(string.Empty, TenantSessionDbConnectionInterceptor.FormatTenantConfigValue(Guid.Empty));
        Assert.Equal(id.ToString("D"), TenantSessionDbConnectionInterceptor.FormatTenantConfigValue(id));
    }

    private sealed class AlwaysApplyTenantInterceptor : TenantSessionDbConnectionInterceptor
    {
        public AlwaysApplyTenantInterceptor(ITenantContext tenantContext)
            : base(tenantContext)
        {
        }

        protected override bool ShouldApply(DbConnection connection) => true;
    }

    private sealed record RecordedCommand(string CommandText, Dictionary<string, object?> Parameters);

    private sealed class RecordingDbConnection : DbConnection
    {
        private readonly ConnectionState _state;

        public RecordingDbConnection(ConnectionState state)
        {
            _state = state;
        }

        public List<RecordedCommand> ExecutedCommands { get; } = [];

        [AllowNull]
        public override string ConnectionString { get; set; } = string.Empty;
        public override string Database => "test";
        public override string DataSource => "test";
        public override string ServerVersion => "17.0";
        public override ConnectionState State => _state;

        public override void ChangeDatabase(string databaseName) => throw new NotSupportedException();
        public override void Close() => throw new NotSupportedException();
        public override void Open() => throw new NotSupportedException();

        protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) =>
            throw new NotSupportedException();

        protected override DbCommand CreateDbCommand() => new RecordingDbCommand(this);
    }

    private sealed class RecordingDbCommand : DbCommand
    {
        private readonly RecordingDbConnection _connection;
        private readonly RecordingDbParameterCollection _parameters = new();

        public RecordingDbCommand(RecordingDbConnection connection)
        {
            _connection = connection;
        }

        [AllowNull]
        public override string CommandText { get; set; } = string.Empty;
        public override int CommandTimeout { get; set; }
        public override CommandType CommandType { get; set; }
        public override bool DesignTimeVisible { get; set; }
        public override UpdateRowSource UpdatedRowSource { get; set; }
        protected override DbConnection? DbConnection { get; set; }
        protected override DbParameterCollection DbParameterCollection => _parameters;
        protected override DbTransaction? DbTransaction { get; set; }

        public override void Cancel() { }

        public override int ExecuteNonQuery()
        {
            var dict = _parameters.Cast<DbParameter>()
                .ToDictionary(p => p.ParameterName, p => p.Value, StringComparer.Ordinal);
            _connection.ExecutedCommands.Add(new RecordedCommand(CommandText, dict));
            return 1;
        }

        public override Task<int> ExecuteNonQueryAsync(CancellationToken cancellationToken) =>
            Task.FromResult(ExecuteNonQuery());

        public override object? ExecuteScalar() => throw new NotSupportedException();
        public override void Prepare() { }

        protected override DbParameter CreateDbParameter() => new RecordingDbParameter();

        protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior) =>
            throw new NotSupportedException();
    }

    private sealed class RecordingDbParameter : DbParameter
    {
        public override DbType DbType { get; set; }
        public override ParameterDirection Direction { get; set; } = ParameterDirection.Input;
        public override bool IsNullable { get; set; }
        [AllowNull]
        public override string ParameterName { get; set; } = string.Empty;
        public override int Size { get; set; }
        [AllowNull]
        public override string SourceColumn { get; set; } = string.Empty;
        public override bool SourceColumnNullMapping { get; set; }
        public override object? Value { get; set; }

        public override void ResetDbType() { }
    }

    private sealed class RecordingDbParameterCollection : DbParameterCollection
    {
        private readonly List<object> _items = [];

        public override int Count => _items.Count;
        public override object SyncRoot => _items;

        public override int Add(object value)
        {
            _items.Add(value);
            return _items.Count - 1;
        }

        public override void AddRange(Array values)
        {
            foreach (var v in values)
            {
                if (v is not null)
                {
                    _items.Add(v);
                }
            }
        }

        public override void Clear() => _items.Clear();
        public override bool Contains(object value) => _items.Contains(value);
        public override bool Contains(string value) => IndexOf(value) >= 0;
        public override void CopyTo(Array array, int index) => ((ICollection)_items).CopyTo(array, index);
        public override IEnumerator GetEnumerator() => _items.GetEnumerator();
        public override int IndexOf(object value) => _items.IndexOf(value);

        public override int IndexOf(string parameterName) =>
            _items.FindIndex(p => ((DbParameter)p).ParameterName == parameterName);

        public override void Insert(int index, object value) => _items.Insert(index, value);
        public override void Remove(object value) => _items.Remove(value);
        public override void RemoveAt(int index) => _items.RemoveAt(index);
        public override void RemoveAt(string parameterName) => RemoveAt(IndexOf(parameterName));

        protected override DbParameter GetParameter(int index) => (DbParameter)_items[index];
        protected override DbParameter GetParameter(string parameterName) => (DbParameter)_items[IndexOf(parameterName)];
        protected override void SetParameter(int index, DbParameter value) => _items[index] = value;
        protected override void SetParameter(string parameterName, DbParameter value) => _items[IndexOf(parameterName)] = value;
    }
}
