using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
namespace Chandanala.ERP.Infrastructure.Persistence;

public static class CrossContextTransaction
{
    public static async Task ExecuteAsync(
        ProcurementDbContext procurementDb,
        OperationsDbContext operationsDb,
        Func<CancellationToken, Task> action,
        CancellationToken cancellationToken = default)
    {
        var connection = procurementDb.Database.GetDbConnection();
        var openedHere = connection.State != ConnectionState.Open;
        if (openedHere)
        {
            await procurementDb.Database.OpenConnectionAsync(cancellationToken);
        }
        await using var transaction = await procurementDb.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            operationsDb.Database.SetDbConnection(connection);
            await operationsDb.Database.UseTransactionAsync(
                transaction.GetDbTransaction(),
                cancellationToken);
            await action(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
        finally
        {
            await operationsDb.Database.UseTransactionAsync(null, cancellationToken);
            if (openedHere)
            {
                await procurementDb.Database.CloseConnectionAsync();
            }
        }
    }
}
