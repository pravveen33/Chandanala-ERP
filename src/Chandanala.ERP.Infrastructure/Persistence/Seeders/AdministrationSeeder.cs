using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Domain.Administration.Entities;
using Chandanala.ERP.Domain.Compliance.Security;
using Microsoft.EntityFrameworkCore;

namespace Chandanala.ERP.Infrastructure.Persistence.Seeders;

public static class AdministrationSeeder
{
    public static async Task SeedAsync(ICoreDbContext db, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(db);

        var existingNames = await db.Roles
            .AsNoTracking()
            .Select(r => r.Name)
            .ToListAsync(ct);

        var existingSet = new HashSet<string>(existingNames, StringComparer.OrdinalIgnoreCase);
        var addedAny = false;

        foreach (var roleDef in PharmacyRoles.All)
        {
            if (existingSet.Contains(roleDef.Name))
            {
                continue;
            }

            db.Roles.Add(Role.Create(roleDef.Name, roleDef.Description));
            existingSet.Add(roleDef.Name);
            addedAny = true;
        }

        if (addedAny)
        {
            await db.SaveChangesAsync(ct);
        }
    }
}
