using System.Data;
using Chandanala.ERP.Application.Operations.Sales;
using Chandanala.ERP.Domain.Operations.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Chandanala.ERP.Infrastructure.Persistence;

public sealed class InvoiceNumberGenerator : IInvoiceNumberGenerator
{
    private readonly OperationsDbContext _operationsDb;
    private readonly TimeProvider _timeProvider;

    public InvoiceNumberGenerator(OperationsDbContext operationsDb, TimeProvider timeProvider)
    {
        _operationsDb = operationsDb ?? throw new ArgumentNullException(nameof(operationsDb));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task<string> NextInvoiceNumberAsync(
        string prefix = "INV",
        DateOnly? date = null,
        CancellationToken cancellationToken = default)
    {
        var normalizedPrefix = string.IsNullOrWhiteSpace(prefix)
            ? throw new ArgumentException("Prefix is required.", nameof(prefix))
            : prefix.Trim().ToUpperInvariant();

        var effectiveDate = date ?? DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime);
        var periodKey = effectiveDate.ToString("yyyyMMdd");

        if (_operationsDb.Database.IsNpgsql())
        {
            return await NextFromPostgresAsync(normalizedPrefix, periodKey, cancellationToken);
        }

        // Fallback for non-relational providers (e.g., unit tests).
        var sequence = await _operationsDb.InvoiceSequences
            .FirstOrDefaultAsync(x => x.Prefix == normalizedPrefix && x.PeriodKey == periodKey, cancellationToken);

        if (sequence is null)
        {
            sequence = InvoiceSequence.Create(normalizedPrefix, periodKey);
            _operationsDb.InvoiceSequences.Add(sequence);
        }

        var formatted = sequence.AllocateNext();
        await _operationsDb.SaveChangesAsync(cancellationToken);
        return formatted;
    }

    private async Task<string> NextFromPostgresAsync(
        string prefix,
        string periodKey,
        CancellationToken cancellationToken)
    {
        var connection = _operationsDb.Database.GetDbConnection();
        var shouldClose = connection.State != ConnectionState.Open;

        if (shouldClose)
        {
            await connection.OpenAsync(cancellationToken);
        }

        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = """
                INSERT INTO operations.invoice_sequences ("Id", "Prefix", "PeriodKey", "NextNumber", "CreatedUtc", "IsDeleted")
                VALUES (@id, @prefix, @periodKey, 2, NOW(), FALSE)
                ON CONFLICT ("Prefix", "PeriodKey")
                DO UPDATE SET
                    "NextNumber" = operations.invoice_sequences."NextNumber" + 1,
                    "LastModifiedUtc" = NOW()
                RETURNING "NextNumber" - 1;
                """;

            if (_operationsDb.Database.CurrentTransaction is { } currentTx)
            {
                command.Transaction = currentTx.GetDbTransaction();
            }

            var idParam = command.CreateParameter();
            idParam.ParameterName = "@id";
            idParam.Value = Guid.NewGuid();
            command.Parameters.Add(idParam);

            var prefixParam = command.CreateParameter();
            prefixParam.ParameterName = "@prefix";
            prefixParam.Value = prefix;
            command.Parameters.Add(prefixParam);

            var periodParam = command.CreateParameter();
            periodParam.ParameterName = "@periodKey";
            periodParam.Value = periodKey;
            command.Parameters.Add(periodParam);

            var scalar = await command.ExecuteScalarAsync(cancellationToken);
            var allocatedNumber = Convert.ToInt32(scalar);
            return InvoiceSequence.FormatInvoiceNumber(prefix, periodKey, allocatedNumber);
        }
        finally
        {
            if (shouldClose)
            {
                await connection.CloseAsync();
            }
        }
    }
}
