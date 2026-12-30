using System.Security.Cryptography;
using System.Text;
using Chandanala.ERP.Domain.Operations.Entities;
using Microsoft.EntityFrameworkCore;

namespace Chandanala.ERP.Infrastructure.Persistence.Seed;

public static class InventoryLocationSeeder
{
    public const string DefaultRetailStoreCode = "RETAIL-MAIN";
    public const string DefaultGodownCode = "GODOWN-MAIN";

    public static IReadOnlyList<InventoryLocation> GetDefaultLocations() =>
    [
        InventoryLocation.Create(
            code: DefaultRetailStoreCode,
            name: "Main Retail Store",
            locationType: InventoryLocationType.Store,
            isRetailSellable: true,
            id: CreateDeterministicGuid(DefaultRetailStoreCode)),
        InventoryLocation.Create(
            code: DefaultGodownCode,
            name: "Main Distribution Godown",
            locationType: InventoryLocationType.Godown,
            isRetailSellable: false,
            id: CreateDeterministicGuid(DefaultGodownCode))
    ];

    public static IReadOnlyList<InventoryLocation> GetMissingLocations(IEnumerable<string> existingCodes)
    {
        var existingSet = new HashSet<string>(existingCodes, StringComparer.OrdinalIgnoreCase);
        return GetDefaultLocations()
            .Where(l => !existingSet.Contains(l.Code))
            .ToList();
    }

    public static async Task<int> SeedAsync(OperationsDbContext db, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(db);

        var existingCodes = await db.InventoryLocations
            .AsNoTracking()
            .Select(l => l.Code)
            .ToListAsync(cancellationToken);

        var missing = GetMissingLocations(existingCodes);
        if (missing.Count == 0)
        {
            return 0;
        }

        db.InventoryLocations.AddRange(missing);
        await db.SaveChangesAsync(cancellationToken);
        return missing.Count;
    }

    private static Guid CreateDeterministicGuid(string code)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"CHANDANALA-INV-LOC:{code}"));
        Span<byte> guidBytes = stackalloc byte[16];
        hash.AsSpan(0, 16).CopyTo(guidBytes);
        guidBytes[6] = (byte)((guidBytes[6] & 0x0F) | 0x50);
        guidBytes[8] = (byte)((guidBytes[8] & 0x3F) | 0x80);
        return new Guid(guidBytes);
    }
}
