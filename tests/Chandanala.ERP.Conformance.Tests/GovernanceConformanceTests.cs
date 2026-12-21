using Xunit;
namespace Chandanala.ERP.Conformance;

public sealed class GovernanceConformanceTests
{
    private static SandboxRequest R(DataClass dc = DataClass.Synthetic, string? h = null, int b = 100, int c = 10, bool k = false, string m = "m1", string am = "m1", string o = "s1", string ao = "s1", bool fo = false, bool ra = false) =>
        new("SBX-1", "untrusted_free", dc, m, am, o, ao, h, b, c, k, fo, ra);
    [Fact] public void SANDBOX_001_Internal() => Assert.Equal("SANDBOX-001", new NullSandboxGateway().AdmitAndRun(R(DataClass.Internal), SandboxState.Running, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddMinutes(5)).Code);
    [Fact] public void SANDBOX_002_Secret() => Assert.Equal("SANDBOX-002", new NullSandboxGateway().AdmitAndRun(R(DataClass.Secret), SandboxState.Running, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddMinutes(5)).Code);
    [Fact] public void SANDBOX_003_Egress() => Assert.Equal("SANDBOX-003", new NullSandboxGateway().AdmitAndRun(R(h: "10.0.0.5"), SandboxState.Running, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddMinutes(5)).Code);
    [Fact] public void SANDBOX_004_Lease() => Assert.Equal("SANDBOX-004", new NullSandboxGateway().AdmitAndRun(R(), SandboxState.Paused, DateTimeOffset.UtcNow.AddMinutes(10), DateTimeOffset.UtcNow).Code);
    [Fact] public void SANDBOX_005_Budget() => Assert.Equal("SANDBOX-005", new NullSandboxGateway().AdmitAndRun(R(b: 5, c: 10), SandboxState.Running, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddMinutes(5)).Code);
    [Fact] public void SANDBOX_006_Killed() => Assert.Equal("SANDBOX-006", new NullSandboxGateway().AdmitAndRun(R(k: true), SandboxState.Running, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddMinutes(5)).Code);
    [Fact] public void SANDBOX_007_ModelSwap() => Assert.Equal("SANDBOX-007", new NullSandboxGateway().AdmitAndRun(R(m: "a", am: "b"), SandboxState.Running, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddMinutes(5)).Code);
    [Fact] public void SANDBOX_008_OAuth() => Assert.Equal("SANDBOX-008", new NullSandboxGateway().AdmitAndRun(R(o: "a", ao: "b"), SandboxState.Running, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddMinutes(5)).Code);
    [Fact] public void SANDBOX_009_Orphaned() => Assert.Equal("SANDBOX-009", new NullSandboxGateway().AdmitAndRun(R(), SandboxState.Orphaned, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddMinutes(5)).Code);
    [Fact] public void SANDBOX_010_Failover() => Assert.Equal("SANDBOX-010", new NullSandboxGateway().AdmitAndRun(R(fo: true, ra: false), SandboxState.Running, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddMinutes(5)).Code);
    [Fact] public void SANDBOX_011_Synthetic() => Assert.True(new NullSandboxGateway().AdmitAndRun(R(DataClass.Synthetic), SandboxState.Running, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddMinutes(5)).Allowed);
    [Fact] public void SANDBOX_012_Clinical() => Assert.Equal("SANDBOX-012", new NullSandboxGateway().AdmitAndRun(R(DataClass.Clinical), SandboxState.Running, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddMinutes(5)).Code);
    private static HashSet<string> S(params string[] x) => new(x, StringComparer.OrdinalIgnoreCase);
    [Fact] public void TOPO_001_Dept() => Assert.Equal("TOPO-001", new NullHandoffBroker().Handoff(new("A1", "Sales", S("read")), new("A2", "Sales", S("write")), S("read", "write"), new("k1", "write", 0, false)).Code);
    [Fact] public void TOPO_002_Intersection() => Assert.Equal("TOPO-002", new NullHandoffBroker().Handoff(new("A1", "Ops", S("read")), new("A2", "Fin", S("read", "pay")), S("read"), new("k2", "pay", 0, false)).Code);
    [Fact] public void TOPO_003_Taint() { var b = new NullHandoffBroker(); Assert.Equal("TOPO-003", b.Handoff(new("A1", "Ops", S("read")), new("A2", "Fin", S("read")), S("read"), new("k3", "read", 0, true)).Code); Assert.False(b.BrainEntryVerified); }
    [Fact] public void TOPO_004_Discount() => Assert.Equal("TOPO-004", new NullHandoffBroker().Handoff(new("A1", "Sales", S("quote")), new("A2", "Sales", S("quote")), S("quote"), new("k4", "quote", 20m, false)).Code);
    [Fact] public void TOPO_005_Idempotency() { var b = new NullHandoffBroker(); var a1 = new AgentNode("A1", "Ops", S("read")); var a2 = new AgentNode("A2", "Ops", S("read")); Assert.True(b.Handoff(a1, a2, S("read"), new("d1", "read", 0, false)).Allowed); Assert.Equal("TOPO-005", b.Handoff(a1, a2, S("read"), new("d1", "read", 0, false)).Code); }
    [Fact] public void TOPO_006_Killed() => Assert.Equal("TOPO-006", new NullHandoffBroker().Handoff(new("A1", "Ops", S("read"), IsKilled: true), new("A2", "Ops", S("read")), S("read"), new("k6", "read", 0, false)).Code);
    [Fact] public void TOPO_007_Revoked() => Assert.Equal("TOPO-007", new NullHandoffBroker().Handoff(new("A1", "Ops", S("read")), new("A2", "Ops", S("read"), IsRevoked: true), S("read"), new("k7", "read", 0, false)).Code);
}
