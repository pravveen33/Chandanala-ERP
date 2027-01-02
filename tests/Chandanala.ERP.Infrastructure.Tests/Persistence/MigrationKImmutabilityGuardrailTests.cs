namespace Chandanala.ERP.Infrastructure.Tests.Persistence;

public sealed class MigrationKImmutabilityGuardrailTests
{
    [Fact]
    public void MigrationK_IsUtf8NoBom_PinsSearchPath_UsesErrCode55000_AndCoversAll7Targets()
    {
        var path = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..", "..", "..", "..", "..",
            "scripts", "migrations", "migration_k_immutability_triggers.sql"));

        Assert.True(File.Exists(path), $"Expected migration K at {path}");

        var bytes = File.ReadAllBytes(path);
        var hasBom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
        Assert.False(hasBom, "migration_k_immutability_triggers.sql must be UTF-8 without BOM.");

        var sql = File.ReadAllText(path);
        Assert.Contains("BEGIN;", sql);
        Assert.Contains("COMMIT;", sql);
        Assert.Contains("SET search_path = pg_catalog, public", sql);
        Assert.Contains("SET search_path = pg_catalog, finance", sql);
        Assert.Contains("USING ERRCODE = '55000'", sql);
        Assert.Contains("REVOKE EXECUTE ON FUNCTION public.chandanala_prevent_mutation() FROM PUBLIC", sql);
        Assert.Contains("core.module_toggle_audit_logs", sql);
        Assert.Contains("docintel.evidence_manifests", sql);
        Assert.Contains("operations.stock_ledger_entries", sql);
        Assert.Contains("public.\"AuditLogs\"", sql);
        Assert.Contains("finance.journal_entries", sql);
        Assert.Contains("finance.journal_entry_lines", sql);
        Assert.Contains("REVOKE INSERT, UPDATE, DELETE ON TABLE public.\"AuditLogs_legacy_bak\" FROM chandanala_app", sql);
        Assert.DoesNotContain("CREATE TRIGGER trg_prevent_audit_logs_legacy", sql);
    }
}
