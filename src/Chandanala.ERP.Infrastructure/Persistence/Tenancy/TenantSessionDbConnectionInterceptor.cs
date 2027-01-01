using System.Data;
using System.Data.Common;
using Chandanala.ERP.Application.Abstractions.Services;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace Chandanala.ERP.Infrastructure.Persistence.Tenancy;

/// <summary>
/// Binds PostgreSQL session setting <c>app.tenant_id</c> whenever a pooled connection is opened.
/// Explicitly resets <c>app.tenant_id</c> to an empty string when no tenant is active so pooled
/// connections never bleed tenant state across requests and RLS policies fail closed.
/// </summary>
public class TenantSessionDbConnectionInterceptor : DbConnectionInterceptor
{
    public const string TenantIdParameterName = "@tenant_id";

    public const string SetTenantConfigSql =
        "SELECT set_config('app.tenant_id', @tenant_id, false);";

    private readonly ITenantContext _tenantContext;

    public TenantSessionDbConnectionInterceptor(ITenantContext tenantContext)
    {
        _tenantContext = tenantContext ?? throw new ArgumentNullException(nameof(tenantContext));
    }

    public static string FormatTenantConfigValue(Guid? tenantId) =>
        tenantId.HasValue && tenantId.Value != Guid.Empty
            ? tenantId.Value.ToString("D")
            : string.Empty;

    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
    {
        if (connection is null || connection.State != ConnectionState.Open || !ShouldApply(connection))
        {
            return;
        }

        using var command = CreateTenantConfigCommand(connection);
        command.ExecuteNonQuery();
    }

    public override async Task ConnectionOpenedAsync(
        DbConnection connection,
        ConnectionEndEventData eventData,
        CancellationToken cancellationToken = default)
    {
        if (connection is null || connection.State != ConnectionState.Open || !ShouldApply(connection))
        {
            return;
        }

        await using var command = CreateTenantConfigCommand(connection);
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    protected virtual bool ShouldApply(DbConnection connection) =>
        connection is NpgsqlConnection;

    private DbCommand CreateTenantConfigCommand(DbConnection connection)
    {
        var command = connection.CreateCommand();
        command.CommandText = SetTenantConfigSql;
        command.CommandType = CommandType.Text;

        var parameter = command.CreateParameter();
        parameter.ParameterName = TenantIdParameterName;
        parameter.DbType = DbType.String;
        parameter.Value = FormatTenantConfigValue(_tenantContext.CurrentTenantId);
        command.Parameters.Add(parameter);

        return command;
    }
}
