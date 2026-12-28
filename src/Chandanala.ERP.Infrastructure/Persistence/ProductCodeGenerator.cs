using System.Data;
using Chandanala.ERP.Application.Medicines.Services;
using Chandanala.ERP.Domain.Medicines.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Chandanala.ERP.Infrastructure.Persistence;

public sealed class ProductCodeGenerator : IProductCodeGenerator
{
    private readonly CatalogDbContext _catalogDb;

    public ProductCodeGenerator(CatalogDbContext catalogDb)
    {
        _catalogDb = catalogDb ?? throw new ArgumentNullException(nameof(catalogDb));
    }

    public async Task<string> NextProductCodeAsync(
        string prefix = ProductCodeSequence.DefaultPrefix,
        CancellationToken cancellationToken = default)
    {
        var normalizedPrefix = string.IsNullOrWhiteSpace(prefix)
            ? throw new ArgumentException("Prefix is required.", nameof(prefix))
            : prefix.Trim().ToUpperInvariant();

        if (_catalogDb.Database.IsNpgsql())
        {
            return await NextFromPostgresAsync(normalizedPrefix, cancellationToken);
        }

        // Fallback for non-relational providers (e.g., unit tests).
        var sequence = await _catalogDb.ProductCodeSequences
            .FirstOrDefaultAsync(x => x.Prefix == normalizedPrefix, cancellationToken);

        if (sequence is null)
        {
            sequence = ProductCodeSequence.Create(normalizedPrefix);
            _catalogDb.ProductCodeSequences.Add(sequence);
        }

        var formatted = sequence.AllocateNext();
        await _catalogDb.SaveChangesAsync(cancellationToken);
        return formatted;
    }

    private async Task<string> NextFromPostgresAsync(
        string prefix,
        CancellationToken cancellationToken)
    {
        var connection = _catalogDb.Database.GetDbConnection();
        var shouldClose = connection.State != ConnectionState.Open;

        if (shouldClose)
        {
            await connection.OpenAsync(cancellationToken);
        }

        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = """
                INSERT INTO catalog.product_code_sequences ("Id", "Prefix", "NextNumber", "CreatedUtc")
                VALUES (@id, @prefix, 2, NOW())
                ON CONFLICT ("Prefix")
                DO UPDATE SET
                    "NextNumber" = catalog.product_code_sequences."NextNumber" + 1,
                    "LastModifiedUtc" = NOW()
                RETURNING "NextNumber" - 1;
                """;

            if (_catalogDb.Database.CurrentTransaction is { } currentTx)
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

            var scalar = await command.ExecuteScalarAsync(cancellationToken);
            var allocatedNumber = Convert.ToInt32(scalar);
            return ProductCodeSequence.FormatProductCode(prefix, allocatedNumber);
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
