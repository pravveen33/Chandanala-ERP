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
        var normalizedPrefix = NormalizePrefix(prefix);
        var effectiveDate = date ?? DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime);
        var periodKey = effectiveDate.ToString("yyyyMMdd");

        var allocated = await AllocateNextNumberAsync(normalizedPrefix, periodKey, cancellationToken);
        return InvoiceSequence.FormatInvoiceNumber(normalizedPrefix, periodKey, allocated);
    }

    public async Task<string> NextFiscalYearInvoiceNumberAsync(
        string prefix = InvoiceSequence.SalesPrefix,
        DateOnly? date = null,
        CancellationToken cancellationToken = default)
    {
        var normalizedPrefix = NormalizePrefix(prefix);
        var effectiveDate = date ?? DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime);
        var fiscalYearKey = InvoiceSequence.ResolveIndianFiscalYearKey(effectiveDate);

        var allocated = await AllocateNextNumberAsync(normalizedPrefix, fiscalYearKey, cancellationToken);
        return InvoiceSequence.FormatFiscalYearInvoiceNumber(normalizedPrefix, fiscalYearKey, allocated);
    }

    private static string NormalizePrefix(string prefix) =>
        string.IsNullOrWhiteSpace(prefix)
            ? throw new ArgumentException("Prefix is required.", nameof(prefix))
            : prefix.Trim().ToUpperInvariant();

    private async Task<int> AllocateNextNumberAsync(
        string normalizedPrefix,
        string periodKey,
        CancellationToken cancellationToken)
    {
        if (_operationsDb.Database.IsNpgsql())
        {
            return await NextNumberFromPostgresAsync(normalizedPrefix, periodKey, cancellationToken);
        }

        // Fallback for non-relational providers (e.g., unit tests).
        var sequence = await _operationsDb.InvoiceSequences
            .FirstOrDefaultAsync(x => x.Prefix == normalizedPrefix && x.PeriodKey == periodKey, cancellationToken);

        if (sequence is null)
        {
            sequence = InvoiceSequence.Create(normalizedPrefix, periodKey);
            _operationsDb.InvoiceSequences.Add(sequence);
        }

        var next = sequence.NextNumber;
        _ = sequence.AllocateNext();
        await _operationsDb.SaveChangesAsync(cancellationToken);
        return next;
    }

    private async Task<int> NextNumberFromPostgresAsync(
        string prefix,
        string periodKey,
        CancellationToken cancellationToken)
    {
        var connection = _operationsDb.Database.GetDbConnection();
        var shouldClose = connection.State != ConnectionState.Open;

        if (shouldClose)
        {
            await _operationsDb.Database.OpenConnectionAsync(cancellationToken);
        }

        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = """
                INSERT INTO operations.invoice_sequences ("Id", "Prefix", "PeriodKey", "NextNumber", "CreatedUtc")
                VALUES (@id, @prefix, @periodKey, 2, NOW())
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
            return Convert.ToInt32(scalar);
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
