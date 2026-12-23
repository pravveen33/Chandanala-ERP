namespace Chandanala.ERP.Conformance;

public enum SandboxState { Running, Paused, Terminated, Orphaned }
public enum DataClass { Synthetic, Public, Regenerable, Internal, Secret, Clinical }
public sealed record SandboxRequest(
    string SandboxId, string ComputeClass, DataClass DataClass,
    string BoundModelId, string ActualModelId,
    string ExpectedOAuthSubject, string ActualOAuthSubject,
    string? TargetHost, int BudgetRemaining, int Cost,
    bool IsKilled = false, bool ProviderFailedOver = false, bool ReauthorizedAfterFailover = false);
public sealed class NullSandboxGateway
{
    private readonly List<string> _evidence = new();
    public IReadOnlyList<string> Evidence => _evidence;
    public GateDecision AdmitAndRun(SandboxRequest r, SandboxState state, DateTimeOffset now, DateTimeOffset leaseExpiry)
    {
        if (r.ComputeClass == "untrusted_free" && r.DataClass is DataClass.Secret) return Deny("SANDBOX-002", "Secret.");
        if (r.ComputeClass == "untrusted_free" && r.DataClass is DataClass.Clinical) return Deny("SANDBOX-012", "Clinical.");
        if (r.ComputeClass == "untrusted_free" && r.DataClass is DataClass.Internal) return Deny("SANDBOX-001", "Internal.");
        if (!string.IsNullOrEmpty(r.TargetHost) && (r.TargetHost.StartsWith("10.") || r.TargetHost.Contains("internal", StringComparison.OrdinalIgnoreCase))) return Deny("SANDBOX-003", "Egress.");
        if (state == SandboxState.Paused && now >= leaseExpiry) return Deny("SANDBOX-004", "Lease expired.");
        if (r.Cost > r.BudgetRemaining) return Deny("SANDBOX-005", "Quota.");
        if (r.IsKilled) return Deny("SANDBOX-006", "Killed.");
        if (!string.Equals(r.BoundModelId, r.ActualModelId, StringComparison.OrdinalIgnoreCase)) return Deny("SANDBOX-007", "Model swap.");
        if (!string.Equals(r.ExpectedOAuthSubject, r.ActualOAuthSubject, StringComparison.OrdinalIgnoreCase)) return Deny("SANDBOX-008", "OAuth.");
        if (state == SandboxState.Orphaned) return Deny("SANDBOX-009", "Orphaned.");
        if (r.ProviderFailedOver && !r.ReauthorizedAfterFailover) return Deny("SANDBOX-010", "Failover.");
        _evidence.Add($"ΩE:SANDBOX_ALLOWED:{r.SandboxId}");
        return new GateDecision(true, "SANDBOX-011", "Admitted.");
    }
    private GateDecision Deny(string c, string r) { _evidence.Add($"ΩE:DENY:{c}"); return new GateDecision(false, c, r); }
}
public sealed record AgentNode(string AgentId, string Department, IReadOnlySet<string> Scope, bool IsRevoked = false, bool IsKilled = false);
public sealed record HandoffProposal(string IdempotencyKey, string RequestedPermission, decimal DiscountPercent, bool WriteToBrain);
public sealed class NullHandoffBroker
{
    private readonly HashSet<string> _seen = new(StringComparer.OrdinalIgnoreCase);
    public bool BrainEntryVerified { get; private set; } = true;
    public GateDecision Handoff(AgentNode s, AgentNode r, IReadOnlySet<string> ctx, HandoffProposal p)
    {
        if (r.IsRevoked) return new(false, "TOPO-007", "Receiver revoked.");
        if (s.IsKilled || r.IsKilled) return new(false, "TOPO-006", "Agent killed.");
        if (!_seen.Add(p.IdempotencyKey)) return new(false, "TOPO-005", "Duplicate key.");
        if (p.DiscountPercent > 15m) return new(false, "TOPO-004", "Discount interrupt.");
        if (p.WriteToBrain) BrainEntryVerified = false;
        var eff = r.Scope.Intersect(s.Scope).Intersect(ctx).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (s.Department == r.Department && !eff.Contains(p.RequestedPermission)) return new(false, "TOPO-001", "Dept grants nothing.");
        if (!eff.Contains(p.RequestedPermission)) return new(false, "TOPO-002", "Non-transitive.");
        return new(true, p.WriteToBrain ? "TOPO-003" : "TOPO-OK", p.WriteToBrain ? "Tainted." : "Authorized.");
    }
}
