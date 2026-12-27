# AI Safety Protocols — CHANDANALA CORE

## MCP Tool Allowlist & NuGet Version-Pinning Checklist

### MCP Tool Security & Allowlisting
- **Deny-by-default allowlisting:** Only explicitly approved MCP servers and tool names may be enabled for a workspace or agent session; unknown tools are blocked by default.
- **Least-privilege scopes:** Grant each MCP server only the minimum required read/write scope (prefer read-only tokens for audits, inspections, and documentation lookups).
- **No auto-approve for side effects:** State-changing actions (database writes, migrations, deployments, secret rotation, PR merges, destructive file operations) require explicit human confirmation before execution.
- **No standing admin credentials:** Never store long-lived admin API keys, database superuser passwords, or personal access tokens in repository files, prompts, or MCP configs.
- **Local `stdio` isolation:** Run local `stdio` MCP servers with minimal filesystem access and no implicit access to production credentials or host secrets.
- **Tool provenance logging:** Record server name, tool name, timestamp, and outcome for audited agent operations without logging secret values or PII.

### .NET 10 NuGet CPM, Lockfile & Vulnerability Gate Hygiene
- **Central Package Management (`Directory.Packages.props`):** Keep `ManagePackageVersionsCentrally=true` and `CentralPackageTransitivePinningEnabled=true`; do not add inline `Version="..."` attributes to `<PackageReference>` entries in `*.csproj` files.
- **Reproducible lockfiles (`Directory.Build.props`):** Keep `RestorePackagesWithLockFile=true` and commit updated `packages.lock.json` files alongside dependency changes. CI enforces `RestoreLockedMode=true` (`--locked-mode`).
- **Automated vulnerability gate (`.github/workflows/nuget-security.yml`):** Run `dotnet list package --vulnerable --include-transitive` on every dependency change; **Critical** and **High** advisories fail the check (`exit 1`), while **Moderate** and **Low** advisories emit warnings for triage.
- **SemVer conflict resolution:** When consolidating package versions across projects, resolve conflicts by semantic version (e.g., `10.0.16` over `10.0.9`, `4.0.2` over `3.1.4`), never alphabetical string order.
- **Encoding hygiene:** Save `.props`, `.csproj`, `.md`, and workflow YAML files as UTF-8 without BOM.
