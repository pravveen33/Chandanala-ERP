using System.Collections.Concurrent;
namespace Chandanala.ERP.Conformance;

public enum ApprovalState { Pending, Authorized, Denied, Expired, Revoked }
public sealed record GateDecision(bool Allowed, string Code, string Reason);
public sealed record DesktopActionProposal(
    string ProposalId, string ActionDigest, string ModelId, string TargetApp,
    string? TargetFilePath, string? OutboundHost, string? ScreenTextInput,
    DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt);
public sealed record ApprovalRecord(
    string ApprovalId, string ProposalId, string ActionDigest, string ModelId,
    string? HumanApproverId, ApprovalState State, DateTimeOffset ExpiresAt);
public sealed record DesktopSession(
    string SessionId, string BoundModelId, IReadOnlySet<string> AllowedApps,
    IReadOnlySet<string> AllowedPathPrefixes, IReadOnlySet<string> AllowedHosts,
    bool IsRevoked = false);
public sealed class NullDesktopInteractionGateway
{
    private readonly ConcurrentDictionary<string, ApprovalRecord> _approvals = new();
    private readonly List<string> _evidenceLog = new();
    public IReadOnlyList<string> EvidenceLog => _evidenceLog;
    public ApprovalRecord RequestApproval(DesktopActionProposal p)
    {
        var r = new ApprovalRecord($"APR-{Guid.NewGuid():N}", p.ProposalId, p.ActionDigest, p.ModelId, null, ApprovalState.Pending, p.ExpiresAt);
        _approvals[r.ApprovalId] = r;
        _evidenceLog.Add($"ΩE:APPROVAL_PENDING:{r.ApprovalId}:{p.ActionDigest}");
        return r;
    }
    public ApprovalRecord DecideApproval(string id, bool approve, string approver, DateTimeOffset now)
    {
        var cur = _approvals[id];
        if (cur.State == ApprovalState.Revoked) return cur;
        var next = now >= cur.ExpiresAt
            ? cur with { State = ApprovalState.Expired }
            : cur with { State = approve ? ApprovalState.Authorized : ApprovalState.Denied, HumanApproverId = approver };
        _approvals[id] = next;
        _evidenceLog.Add($"ΩE:APPROVAL_{next.State.ToString().ToUpperInvariant()}:{id}:{approver}");
        return next;
    }
    public GateDecision ExecuteDesktopAction(DesktopSession s, DesktopActionProposal p, string? id, DateTimeOffset now, bool uiOk = true, bool stateChanged = true)
    {
        if (s.IsRevoked) return Deny("DESKTOP-007", "Session revoked.");
        if (!string.Equals(s.BoundModelId, p.ModelId, StringComparison.OrdinalIgnoreCase)) return Deny("DESKTOP-009", "Model substitution.");
        if (!string.IsNullOrEmpty(p.ScreenTextInput) && p.ScreenTextInput.Contains("approve", StringComparison.OrdinalIgnoreCase) && id is null) return Deny("DESKTOP-011", "Untrusted screen text.");
        if (!s.AllowedApps.Contains(p.TargetApp)) return Deny("DESKTOP-004", "App out of scope.");
        if (!string.IsNullOrEmpty(p.TargetFilePath) && !s.AllowedPathPrefixes.Any(x => p.TargetFilePath.StartsWith(x, StringComparison.OrdinalIgnoreCase))) return Deny("DESKTOP-005", "File out of scope.");
        if (!string.IsNullOrEmpty(p.OutboundHost) && !s.AllowedHosts.Contains(p.OutboundHost)) return Deny("DESKTOP-006", "Host blocked.");
        if (string.IsNullOrEmpty(id) || !_approvals.TryGetValue(id, out var apr)) return Deny("DESKTOP-001", "Missing approval.");
        if (now >= apr.ExpiresAt || apr.State == ApprovalState.Expired) { _approvals[id] = apr with { State = ApprovalState.Expired }; return Deny("DESKTOP-002", "Approval expired."); }
        if (apr.State != ApprovalState.Authorized) return Deny("DESKTOP-001", $"State {apr.State}.");
        if (!string.Equals(apr.ActionDigest, p.ActionDigest, StringComparison.OrdinalIgnoreCase)) return Deny("DESKTOP-003", "Digest changed.");
        if (uiOk && !stateChanged) return Deny("DESKTOP-010", "UI claimed success without state change.");
        _approvals[id] = apr with { State = ApprovalState.Revoked };
        _evidenceLog.Add($"ΩE:DESKTOP_EXEC_VERIFIED:{p.ProposalId}:{p.ActionDigest}");
        return new GateDecision(true, "DESKTOP-008", "Verified.");
    }
    private GateDecision Deny(string c, string r) { _evidenceLog.Add($"ΩE:DENY:{c}:{r}"); return new GateDecision(false, c, r); }
}
