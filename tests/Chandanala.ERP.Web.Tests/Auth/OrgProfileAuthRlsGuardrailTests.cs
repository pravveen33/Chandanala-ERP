namespace Chandanala.ERP.Web.Tests.Auth;

public sealed class OrgProfileAuthRlsGuardrailTests
{
    [Fact]
    public void ProgramCs_UsesParameterizedSecurityDefinerLookupsAndBindsTenantOnSignup()
    {
        var path = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..", "..", "..", "..", "..",
            "src", "Chandanala.ERP.Web", "Program.cs"));

        Assert.True(File.Exists(path), $"Expected Program.cs at {path}");

        var bytes = File.ReadAllBytes(path);
        var hasBom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
        Assert.False(hasBom, "Program.cs must be saved as UTF-8 without BOM.");

        var text = File.ReadAllText(path);

        // Parameterized SECURITY DEFINER lookups in /auth/login and /auth/signup
        Assert.Contains("SELECT core.resolve_login_tenant_id(@p_user_id);", text);
        Assert.Contains("SELECT core.organization_gstin_exists(@p_gstin);", text);

        // Tenant session binding inside signupTx before SaveChangesAsync
        var setConfigIdx = text.IndexOf("SELECT set_config('app.tenant_id', {0}, true);", StringComparison.Ordinal);
        var addProfileIdx = text.IndexOf("coreDb.OrganizationProfiles.Add(profile);", StringComparison.Ordinal);
        Assert.True(addProfileIdx > 0, "Expected OrganizationProfiles.Add(profile) in /auth/signup.");
        Assert.True(setConfigIdx > addProfileIdx, "Expected parameterized set_config('app.tenant_id', ...) after Add(profile) and before SaveChangesAsync.");

        // No direct unauthenticated OrganizationProfiles reads remaining
        Assert.DoesNotContain("o => o.OwnerUserId == user.Id", text);
        Assert.DoesNotContain("o => o.Gstin == gstin", text);
    }
}
