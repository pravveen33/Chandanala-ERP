using Chandanala.ERP.Domain.Compliance.Security;

namespace Chandanala.ERP.Domain.Tests.Compliance;

public sealed class PharmacyRbacCatalogTests
{
    [Fact]
    public void PharmacyRoles_DefinesAllSixRequiredRoles()
    {
        var names = PharmacyRoles.All.Select(r => r.Name).ToHashSet(StringComparer.Ordinal);

        Assert.Equal(6, PharmacyRoles.All.Count);
        Assert.Contains(PharmacyRoles.Administrator, names);
        Assert.Contains(PharmacyRoles.RegisteredPharmacist, names);
        Assert.Contains(PharmacyRoles.BillingOperator, names);
        Assert.Contains(PharmacyRoles.InventoryManager, names);
        Assert.Contains(PharmacyRoles.PurchaseManager, names);
        Assert.Contains(PharmacyRoles.ComplianceAuditor, names);
    }

    [Fact]
    public void BillingOperator_HasNoApprovalVerificationOrStockAdjustmentPermissions()
    {
        var perms = PharmacyRoles.GetPermissionsForRole(PharmacyRoles.BillingOperator);

        Assert.Contains(CompliancePermissions.PrescriptionsView, perms);
        Assert.Contains(CompliancePermissions.PrescriptionsUpload, perms);
        Assert.Contains(CompliancePermissions.DispensingBillApproved, perms);

        Assert.DoesNotContain(CompliancePermissions.PrescriptionsVerify, perms);
        Assert.DoesNotContain(CompliancePermissions.DispensingApprove, perms);
        Assert.DoesNotContain(CompliancePermissions.StockReconcile, perms);
        Assert.DoesNotContain(CompliancePermissions.RulesManage, perms);
    }

    [Fact]
    public void RegisteredPharmacist_HasVerificationAndDispensingApprovalPermissions()
    {
        var perms = PharmacyRoles.GetPermissionsForRole(PharmacyRoles.RegisteredPharmacist);

        Assert.Contains(CompliancePermissions.PrescriptionsVerify, perms);
        Assert.Contains(CompliancePermissions.DispensingValidate, perms);
        Assert.Contains(CompliancePermissions.DispensingApprove, perms);
    }

    [Fact]
    public void ComplianceAuditor_IsStrictlyReadAndExportOnly()
    {
        var perms = PharmacyRoles.GetPermissionsForRole(PharmacyRoles.ComplianceAuditor);

        Assert.Equal(3, perms.Count);
        Assert.Contains(CompliancePermissions.PrescriptionsView, perms);
        Assert.Contains(CompliancePermissions.RegistersView, perms);
        Assert.Contains(CompliancePermissions.RegistersExport, perms);

        Assert.DoesNotContain(CompliancePermissions.PrescriptionsUpload, perms);
        Assert.DoesNotContain(CompliancePermissions.PrescriptionsVerify, perms);
        Assert.DoesNotContain(CompliancePermissions.DispensingApprove, perms);
        Assert.DoesNotContain(CompliancePermissions.StockReconcile, perms);
        Assert.DoesNotContain(CompliancePermissions.RulesManage, perms);
    }
}
