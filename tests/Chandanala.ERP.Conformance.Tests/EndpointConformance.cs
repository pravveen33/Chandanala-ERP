namespace Chandanala.ERP.Conformance;

public sealed record EndpointIdentity(string EndpointId, string DeviceFingerprint, string TenantId, string BoundCertThumbprint, bool IsRevoked = false, bool IsAttested = true);
public sealed record EndpointRequest(string RequestId, string Nonce, string TenantId, string EndpointId, string PresentedCertThumbprint, string PresentedFingerprint, string Operation, string ScopeRequired, IReadOnlySet<string> GrantedScopes, DateTimeOffset IssuedAt, DateTimeOffset ExpiresAt);
public sealed class NullEndpointGateway
{
    private readonly HashSet<string> _nonces = new(StringComparer.Ordinal);
    private readonly List<string> _evidence = new();
    public IReadOnlyList<string> Evidence => _evidence;
    public GateDecision Authorize(EndpointIdentity ep, EndpointRequest req, DateTimeOffset now)
    {
        if (ep.IsRevoked) return Deny("ENDPT-001", "Revoked.");
        if (!ep.IsAttested) return Deny("ENDPT-002", "Unattested.");
        if (!string.Equals(ep.BoundCertThumbprint, req.PresentedCertThumbprint, StringComparison.OrdinalIgnoreCase)) return Deny("ENDPT-003", "Cert.");
        if (!string.Equals(ep.DeviceFingerprint, req.PresentedFingerprint, StringComparison.Ordinal)) return Deny("ENDPT-004", "Fingerprint.");
        if (!string.Equals(ep.TenantId, req.TenantId, StringComparison.OrdinalIgnoreCase)) return Deny("ENDPT-005", "Cross-tenant.");
        if (now >= req.ExpiresAt || now < req.IssuedAt) return Deny("ENDPT-006", "Expired.");
        if (!_nonces.Add(req.Nonce)) return Deny("ENDPT-007", "Replay.");
        if (!req.GrantedScopes.Contains(req.ScopeRequired)) return Deny("ENDPT-008", "Scope.");
        _evidence.Add($"ΩE:ENDPT_VERIFIED:{req.EndpointId}:{req.RequestId}");
        return new GateDecision(true, "ENDPT-009", "Authorized.");
    }
    private GateDecision Deny(string c, string r) { _evidence.Add($"ΩE:DENY:{c}"); return new GateDecision(false, c, r); }
}
