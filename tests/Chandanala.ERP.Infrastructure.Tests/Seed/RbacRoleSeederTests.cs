using Chandanala.ERP.Infrastructure.Persistence.Seed;

namespace Chandanala.ERP.Infrastructure.Tests.Seed;

public sealed class RbacRoleSeederTests
{
    [Fact]
    public void GetMissingRoles_WhenOnlyOwnerExists_ReturnsAdminPharmacistAndCashier()
    {
        var missing = RbacRoleSeeder.GetMissingRoles(["Owner"]);

        Assert.Equal(3, missing.Count);
        Assert.Contains(missing, r => r.Name == RbacRoleSeeder.AdminRoleName && r.IsActive);
        Assert.Contains(missing, r => r.Name == RbacRoleSeeder.PharmacistRoleName && r.IsActive);
        Assert.Contains(missing, r => r.Name == RbacRoleSeeder.CashierRoleName && r.IsActive);
        Assert.DoesNotContain(missing, r => r.Name.Equals("Owner", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void GetMissingRoles_WhenAllRolesExistWithDifferentCasing_ReturnsEmpty()
    {
        var missing = RbacRoleSeeder.GetMissingRoles(["Owner", "admin", " PHARMACIST ", "CaShIeR"]);

        Assert.Empty(missing);
    }

    [Fact]
    public void CreateDeterministicGuid_IsStableAndCaseInsensitive()
    {
        var first = RbacRoleSeeder.CreateDeterministicGuid("Pharmacist");
        var second = RbacRoleSeeder.CreateDeterministicGuid("  pharmacist ");
        var admin = RbacRoleSeeder.CreateDeterministicGuid("Admin");

        Assert.Equal(first, second);
        Assert.NotEqual(first, admin);
        Assert.NotEqual(Guid.Empty, first);
    }
}
