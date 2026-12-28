using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Domain.Medicines.Entities;
using Microsoft.EntityFrameworkCore;

namespace Chandanala.ERP.Infrastructure.Persistence.Seed;

public static class MedicineCategorySeeder
{
    private static readonly (string Code, string Name)[] BaselineDefinitions =
    [
        ("PHARMA", "Pharma"),
        ("PCD", "PCD"),
        ("GENERAL", "General"),
        ("OTC", "OTC"),
        ("SURGICAL", "Surgical"),
        ("GENERIC_BRAND", "Generic Brand")
    ];

    public static IReadOnlyList<Category> GetBaselineCategories() =>
        BaselineDefinitions
            .Select(d => Category.Create(d.Code, d.Name))
            .ToList();

    public static IReadOnlyList<Category> GetMissingCategories(IEnumerable<string> existingCodes)
    {
        var existingSet = new HashSet<string>(existingCodes, StringComparer.OrdinalIgnoreCase);
        return GetBaselineCategories()
            .Where(c => !existingSet.Contains(c.Code))
            .ToList();
    }

    public static async Task<int> SeedAsync(ICatalogDbContext db, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(db);

        var existingCodes = await db.Categories
            .AsNoTracking()
            .Select(c => c.Code)
            .ToListAsync(cancellationToken);

        var missing = GetMissingCategories(existingCodes);
        if (missing.Count == 0)
        {
            return 0;
        }

        db.Categories.AddRange(missing);
        await db.SaveChangesAsync(cancellationToken);
        return missing.Count;
    }
}
