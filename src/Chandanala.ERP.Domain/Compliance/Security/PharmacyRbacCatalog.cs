namespace Chandanala.ERP.Domain.Compliance.Security;

public static class CompliancePermissions
{
    public const string PrescriptionsView = "compliance.prescriptions.view";
    public const string PrescriptionsUpload = "compliance.prescriptions.upload";
    public const string PrescriptionsVerify = "compliance.prescriptions.verify";

    public const string DispensingValidate = "compliance.dispensing.validate";
    public const string DispensingApprove = "compliance.dispensing.approve";
    public const string DispensingBillApproved = "compliance.dispensing.bill_approved";

    public const string RegistersView = "compliance.registers.view";
    public const string RegistersExport = "compliance.registers.export";

    public const string StockReconcile = "compliance.stock.reconcile";
    public const string SuppliersVerify = "compliance.suppliers.verify";
    public const string RulesManage = "compliance.rules.manage";

    public static IReadOnlyList<string> All { get; } =
    [
        PrescriptionsView,
        PrescriptionsUpload,
        PrescriptionsVerify,
        DispensingValidate,
        DispensingApprove,
        DispensingBillApproved,
        RegistersView,
        RegistersExport,
        StockReconcile,
        SuppliersVerify,
        RulesManage
    ];
}

public sealed record PharmacyRoleDefinition(
    string Name,
    string Description,
    IReadOnlySet<string> Permissions);

public static class PharmacyRoles
{
    public const string Administrator = "Administrator";
    public const string RegisteredPharmacist = "Registered Pharmacist";
    public const string BillingOperator = "Billing Operator";
    public const string InventoryManager = "Inventory Manager";
    public const string PurchaseManager = "Purchase Manager";
    public const string ComplianceAuditor = "Compliance Auditor";

    public static IReadOnlyList<PharmacyRoleDefinition> All { get; } =
    [
        new(
            Administrator,
            "System administrator with full governance and compliance configuration access.",
            new HashSet<string>(CompliancePermissions.All, StringComparer.OrdinalIgnoreCase)),

        new(
            RegisteredPharmacist,
            "Licensed pharmacist authorized to verify prescriptions and approve controlled dispensing.",
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                CompliancePermissions.PrescriptionsView,
                CompliancePermissions.PrescriptionsUpload,
                CompliancePermissions.PrescriptionsVerify,
                CompliancePermissions.DispensingValidate,
                CompliancePermissions.DispensingApprove,
                CompliancePermissions.RegistersView,
                CompliancePermissions.RegistersExport
            }),

        new(
            BillingOperator,
            "POS billing operator authorized to upload prescriptions and bill pharmacist-approved dispensing only.",
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                CompliancePermissions.PrescriptionsView,
                CompliancePermissions.PrescriptionsUpload,
                CompliancePermissions.DispensingBillApproved
            }),

        new(
            InventoryManager,
            "Inventory manager authorized to reconcile controlled stock and view compliance registers.",
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                CompliancePermissions.RegistersView,
                CompliancePermissions.StockReconcile
            }),

        new(
            PurchaseManager,
            "Purchase manager authorized to verify supplier licences and view compliance registers.",
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                CompliancePermissions.SuppliersVerify,
                CompliancePermissions.RegistersView
            }),

        new(
            ComplianceAuditor,
            "Read-only compliance auditor authorized to view and export registers and prescriptions.",
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                CompliancePermissions.PrescriptionsView,
                CompliancePermissions.RegistersView,
                CompliancePermissions.RegistersExport
            })
    ];

    public static IReadOnlySet<string> GetPermissionsForRole(string roleName)
    {
        var match = All.FirstOrDefault(
            r => string.Equals(r.Name, roleName?.Trim(), StringComparison.OrdinalIgnoreCase));

        return match?.Permissions ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    }
}
