namespace Chandanala.ERP.Domain.Core;

public static class ModuleToggleCatalog
{
    public const string D1Wholesale = "D1_Wholesale";
    public const string D2RetailPos = "D2_RetailPos";
    public const string D3Inventory = "D3_Inventory";
    public const string D4CommercialOps = "D4_CommercialOps";
    public const string D5Compliance = "D5_Compliance";
    public const string D6Interoperability = "D6_Interoperability";
    public const string D7EdgeSyncRecovery = "D7_EdgeSyncRecovery";
    public const string D8IdentityAuditSecurity = "D8_IdentityAuditSecurity";
    public const string D9OptionalAI = "D9_OptionalAI";
    public const string DocIntel = "DocIntel";

    private static readonly HashSet<string> FoundationalKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        D1Wholesale,
        D3Inventory,
        D4CommercialOps,
        D5Compliance,
        D6Interoperability,
        D7EdgeSyncRecovery,
        D8IdentityAuditSecurity
    };

    public static readonly DateTimeOffset BaselineEffectiveUtc = new(2026, 8, 21, 0, 0, 0, TimeSpan.Zero);

    public static bool IsFoundational(string? moduleKey)
        => !string.IsNullOrWhiteSpace(moduleKey) && FoundationalKeys.Contains(moduleKey.Trim());

    public static IReadOnlyList<ModuleToggle> CreateDefaults() =>
    [
        ModuleToggle.Create(D1Wholesale, "Wholesale Operations", ModuleToggleTier.Foundational, true, reason: "D1-D9 baseline", changedBy: "system", approvedBy: "system", effectiveFromUtc: BaselineEffectiveUtc, id: Guid.Parse("11111111-1111-1111-1111-000000000001")),
        ModuleToggle.Create(D3Inventory, "Inventory & Batch Management", ModuleToggleTier.Foundational, true, reason: "D1-D9 baseline", changedBy: "system", approvedBy: "system", effectiveFromUtc: BaselineEffectiveUtc, id: Guid.Parse("11111111-1111-1111-1111-000000000003")),
        ModuleToggle.Create(D4CommercialOps, "Commercial Operations", ModuleToggleTier.Foundational, true, reason: "D1-D9 baseline", changedBy: "system", approvedBy: "system", effectiveFromUtc: BaselineEffectiveUtc, id: Guid.Parse("11111111-1111-1111-1111-000000000004")),
        ModuleToggle.Create(D5Compliance, "Regulatory Compliance", ModuleToggleTier.Foundational, true, reason: "D1-D9 baseline", changedBy: "system", approvedBy: "system", effectiveFromUtc: BaselineEffectiveUtc, id: Guid.Parse("11111111-1111-1111-1111-000000000005")),
        ModuleToggle.Create(D6Interoperability, "Interoperability", ModuleToggleTier.Foundational, true, reason: "D1-D9 baseline", changedBy: "system", approvedBy: "system", effectiveFromUtc: BaselineEffectiveUtc, id: Guid.Parse("11111111-1111-1111-1111-000000000006")),
        ModuleToggle.Create(D7EdgeSyncRecovery, "Edge Sync & Recovery", ModuleToggleTier.Foundational, true, reason: "D1-D9 baseline", changedBy: "system", approvedBy: "system", effectiveFromUtc: BaselineEffectiveUtc, id: Guid.Parse("11111111-1111-1111-1111-000000000007")),
        ModuleToggle.Create(D8IdentityAuditSecurity, "Identity, Audit & Security", ModuleToggleTier.Foundational, true, reason: "D1-D9 baseline", changedBy: "system", approvedBy: "system", effectiveFromUtc: BaselineEffectiveUtc, id: Guid.Parse("11111111-1111-1111-1111-000000000008")),
        ModuleToggle.Create(D2RetailPos, "Retail POS", ModuleToggleTier.Operational, true, reason: "D1-D9 baseline", changedBy: "system", approvedBy: "system", effectiveFromUtc: BaselineEffectiveUtc, id: Guid.Parse("11111111-1111-1111-1111-000000000002")),
        ModuleToggle.Create(D9OptionalAI, "Optional AI Capabilities", ModuleToggleTier.Optional, false, reason: "Fail-closed default", changedBy: "system", approvedBy: "system", effectiveFromUtc: BaselineEffectiveUtc, id: Guid.Parse("11111111-1111-1111-1111-000000000009")),
        ModuleToggle.Create(DocIntel, "Document Intelligence", ModuleToggleTier.Optional, false, dependsOnKeys: D9OptionalAI, reason: "Fail-closed default", changedBy: "system", approvedBy: "system", effectiveFromUtc: BaselineEffectiveUtc, id: Guid.Parse("11111111-1111-1111-1111-000000000010"))
    ];
}
