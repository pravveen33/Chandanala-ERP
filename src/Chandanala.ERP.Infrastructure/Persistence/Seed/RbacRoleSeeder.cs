using System.Security.Cryptography;
using System.Text;
using Chandanala.ERP.Domain.Administration.Entities;
using Microsoft.EntityFrameworkCore;

namespace Chandanala.ERP.Infrastructure.Persistence.Seed;

/// <summary>
/// Idempotent seeder ensuring default RBAC roles (<c>Admin</c>, <c>Pharmacist</c>, <c>Cashier</c>)
/// exist in <c>public."Roles"</c> without altering the existing <c>Owner</c> role or user assignments.
/// </summary>
public static class RbacRoleSeeder
{
    public const string AdminRoleName = "Admin";
    public const string PharmacistRoleName = "Pharmacist";
    public const string CashierRoleName = "Cashier";

    public static IReadOnlyList<Role> GetDefaultRoles() =>
    [
        CreateRole(
            AdminRoleName,
            "Pharmacy / distribution administrator with configuration and user management access."),
        CreateRole(
            PharmacistRoleName,
            "Registered pharmacist authorized for dispensing, compliance review, and stock verification."),
        CreateRole(
            CashierRoleName,
            "Counter cashier with retail billing and read-only lookup access (fail-closed on admin actions).")
    ];

    public static IReadOnlyList<Role> GetMissingRoles(IEnumerable<string> existingRoleNames)
    {
        ArgumentNullException.ThrowIfNull(existingRoleNames);

        var existingSet = new HashSet<string>(
            existingRoleNames.Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => n.Trim()),
            StringComparer.OrdinalIgnoreCase);

        return GetDefaultRoles()
            .Where(r => !existingSet.Contains(r.Name))
            .ToList();
    }

    public static async Task<int> SeedAsync(
        CoreDbContext db,
        TimeProvider? timeProvider = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(db);

        var existingNames = await db.Roles
            .AsNoTracking()
            .Select(r => r.Name)
            .ToListAsync(cancellationToken);

        var missing = GetMissingRoles(existingNames);
        if (missing.Count == 0)
        {
            return 0;
        }

        var nowUtc = (timeProvider ?? TimeProvider.System).GetUtcNow().UtcDateTime;
        foreach (var role in missing)
        {
            var entry = db.Entry(role);
            entry.Property(r => r.Id).CurrentValue = CreateDeterministicGuid(role.Name);
            entry.Property(r => r.CreatedUtc).CurrentValue = DateTime.SpecifyKind(nowUtc, DateTimeKind.Unspecified);
            entry.Property(r => r.CreatedBy).CurrentValue = "SYSTEM_SEED";
        }

        db.Roles.AddRange(missing);
        await db.SaveChangesAsync(cancellationToken);
        return missing.Count;
    }

    private static Role CreateRole(string name, string description) =>
        Role.Create(name, description, isActive: true);

    public static Guid CreateDeterministicGuid(string roleName)
    {
        var key = roleName.Trim().ToUpperInvariant();
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"CHANDANALA-RBAC-ROLE:{key}"));
        Span<byte> guidBytes = stackalloc byte[16];
        hash.AsSpan(0, 16).CopyTo(guidBytes);
        guidBytes[6] = (byte)((guidBytes[6] & 0x0F) | 0x50);
        guidBytes[8] = (byte)((guidBytes[8] & 0x3F) | 0x80);
        return new Guid(guidBytes);
    }
}
