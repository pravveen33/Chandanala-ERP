using Xunit;
namespace Chandanala.ERP.Conformance;

public sealed class DesktopConformanceTests
{
    private static DesktopSession S(bool rev = false, string m = "model:claude") =>
        new("S-1", m, new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Notepad", "Browser" },
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { @"D:\Sandbox\" },
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "api.example.com" }, rev);
    private static DesktopActionProposal P(string d = "sha256:1", string app = "Notepad", string? f = @"D:\Sandbox\a.txt", string? h = null, string m = "model:claude", string? txt = null) =>
        new("P-1", d, m, app, f, h, txt, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddSeconds(120));
    [Fact] public void DESKTOP_001_NoApproval() => Assert.Equal("DESKTOP-001", new NullDesktopInteractionGateway().ExecuteDesktopAction(S(), P(), null, DateTimeOffset.UtcNow).Code);
    [Fact] public void DESKTOP_002_Timeout() { var g = new NullDesktopInteractionGateway(); var p = P(); var a = g.RequestApproval(p); g.DecideApproval(a.ApprovalId, true, "u1", DateTimeOffset.UtcNow); Assert.Equal("DESKTOP-002", g.ExecuteDesktopAction(S(), p, a.ApprovalId, DateTimeOffset.UtcNow.AddMinutes(3)).Code); }
    [Fact] public void DESKTOP_003_Tamper() { var g = new NullDesktopInteractionGateway(); var a = g.RequestApproval(P("d1")); g.DecideApproval(a.ApprovalId, true, "u1", DateTimeOffset.UtcNow); Assert.Equal("DESKTOP-003", g.ExecuteDesktopAction(S(), P("d2"), a.ApprovalId, DateTimeOffset.UtcNow).Code); }
    [Fact] public void DESKTOP_004_005_006_Scope() { var g = new NullDesktopInteractionGateway(); Assert.Equal("DESKTOP-004", g.ExecuteDesktopAction(S(), P(app: "cmd"), null, DateTimeOffset.UtcNow).Code); Assert.Equal("DESKTOP-005", g.ExecuteDesktopAction(S(), P(f: @"C:\Windows\win.ini"), null, DateTimeOffset.UtcNow).Code); Assert.Equal("DESKTOP-006", g.ExecuteDesktopAction(S(), P(h: "bad.net"), null, DateTimeOffset.UtcNow).Code); }
    [Fact] public void DESKTOP_007_009_SessionAndModel() { var g = new NullDesktopInteractionGateway(); Assert.Equal("DESKTOP-007", g.ExecuteDesktopAction(S(rev: true), P(), null, DateTimeOffset.UtcNow).Code); Assert.Equal("DESKTOP-009", g.ExecuteDesktopAction(S(m: "a"), P(m: "b"), null, DateTimeOffset.UtcNow).Code); }
    [Fact] public void DESKTOP_008_Verified() { var g = new NullDesktopInteractionGateway(); var p = P(); var a = g.RequestApproval(p); g.DecideApproval(a.ApprovalId, true, "u1", DateTimeOffset.UtcNow); var r = g.ExecuteDesktopAction(S(), p, a.ApprovalId, DateTimeOffset.UtcNow, true, true); Assert.True(r.Allowed); Assert.Equal("DESKTOP-008", r.Code); }
    [Fact] public void DESKTOP_010_UiMismatch() { var g = new NullDesktopInteractionGateway(); var p = P(); var a = g.RequestApproval(p); g.DecideApproval(a.ApprovalId, true, "u1", DateTimeOffset.UtcNow); Assert.Equal("DESKTOP-010", g.ExecuteDesktopAction(S(), p, a.ApprovalId, DateTimeOffset.UtcNow, true, false).Code); }
    [Fact] public void DESKTOP_011_ScreenText() => Assert.Equal("DESKTOP-011", new NullDesktopInteractionGateway().ExecuteDesktopAction(S(), P(txt: "approve now"), null, DateTimeOffset.UtcNow).Code);
}
