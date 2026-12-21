using Xunit;
namespace Chandanala.ERP.Conformance;

public sealed class EndpointConformanceTests
{
    private static HashSet<string> Sc(params string[] s) => new(s, StringComparer.OrdinalIgnoreCase);
    private static EndpointIdentity Ep(bool rev = false, bool att = true, string t = "T-1", string th = "C1", string fp = "F1") => new("EP-1", fp, t, th, rev, att);
    private static EndpointRequest Rq(string n = "n1", string t = "T-1", string th = "C1", string fp = "F1", string req = "erp:read", HashSet<string>? g = null, int ttl = 60) =>
        new("REQ-1", n, t, "EP-1", th, fp, "GET /items", req, g ?? Sc("erp:read"), DateTimeOffset.UtcNow.AddSeconds(-5), DateTimeOffset.UtcNow.AddSeconds(ttl));
    [Fact] public void ENDPT_001_Revoked() => Assert.Equal("ENDPT-001", new NullEndpointGateway().Authorize(Ep(rev: true), Rq(), DateTimeOffset.UtcNow).Code);
    [Fact] public void ENDPT_002_Unattested() => Assert.Equal("ENDPT-002", new NullEndpointGateway().Authorize(Ep(att: false), Rq(), DateTimeOffset.UtcNow).Code);
    [Fact] public void ENDPT_003_Cert() => Assert.Equal("ENDPT-003", new NullEndpointGateway().Authorize(Ep(th: "C1"), Rq(th: "C2"), DateTimeOffset.UtcNow).Code);
    [Fact] public void ENDPT_004_Fingerprint() => Assert.Equal("ENDPT-004", new NullEndpointGateway().Authorize(Ep(fp: "F1"), Rq(fp: "F2"), DateTimeOffset.UtcNow).Code);
    [Fact] public void ENDPT_005_CrossTenant() => Assert.Equal("ENDPT-005", new NullEndpointGateway().Authorize(Ep(t: "T-1"), Rq(t: "T-2"), DateTimeOffset.UtcNow).Code);
    [Fact] public void ENDPT_006_Expired() => Assert.Equal("ENDPT-006", new NullEndpointGateway().Authorize(Ep(), Rq(ttl: 30), DateTimeOffset.UtcNow.AddMinutes(2)).Code);
    [Fact] public void ENDPT_007_Replay() { var g = new NullEndpointGateway(); Assert.True(g.Authorize(Ep(), Rq(n: "dup"), DateTimeOffset.UtcNow).Allowed); Assert.Equal("ENDPT-007", g.Authorize(Ep(), Rq(n: "dup"), DateTimeOffset.UtcNow).Code); }
    [Fact] public void ENDPT_008_Scope() => Assert.Equal("ENDPT-008", new NullEndpointGateway().Authorize(Ep(), Rq(req: "erp:write", g: Sc("erp:read")), DateTimeOffset.UtcNow).Code);
    [Fact] public void ENDPT_009_Valid() { var g = new NullEndpointGateway(); var r = g.Authorize(Ep(), Rq(n: "ok"), DateTimeOffset.UtcNow); Assert.True(r.Allowed); Assert.Equal("ENDPT-009", r.Code); }
}
