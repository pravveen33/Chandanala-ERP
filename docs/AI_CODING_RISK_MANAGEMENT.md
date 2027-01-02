# AI-Coding Risk Management — CHANDANALA CORE™

> **Applies to:** `pravveen33/Chandanala-ERP` (`.NET 10`, `Blazor`, `EF Core 10`, `PostgreSQL 17`)  
> **Encoding:** UTF-8 without BOM (`HAS_BOM=False`)

This document defines the 4-layer engineering control model governing AI-assisted coding, auditing, database migrations, and pull requests in **CHANDANALA CORE™**.

---

## 1. The 4-Layer Risk Control Model

### Layer 1 — Workspace & Blast-Radius Isolation
- **Isolated git worktrees:** Run concurrent slices (`doc-1`, `purchase-summary`, `pos-3`, etc.) in dedicated sibling worktrees branched from `origin/main` so pending drafts never contaminate another PR.
- **Read-only DB inspection:** Agents inspect live `chandanala_erp` strictly inside `BEGIN READ ONLY; ... ROLLBACK;` using least-privilege `chandanala_app`.
- **Human-applied DDL/DML:** Agents draft idempotent SQL migrations (`BEGIN; ... COMMIT;`) only; schema changes, `GRANT`/`REVOKE`, and data backfills are reviewed and executed manually by the owner as `postgres`.
- **No secrets or PII:** Connection strings, passwords, API keys, OAuth tokens, and patient/supplier PII are never printed, logged, committed, or pasted into prompts.

### Layer 2 — Deterministic Verification Gates
Every PR targeting `main` must pass these objective checks before merge:
- **UTF-8 without BOM (`HAS_BOM=False`)** on all created/modified `.sql`, `.cs`, `.razor`, `.css`, `.ps1`, `.yml`, and `.md` files.
- **Forbidden Razor injection ban:** Zero `@inject AppDbContext`, `@inject CoreDbContext`, `@inject OperationsDbContext`, or `SaveChanges`/`SaveChangesAsync` in new/refactored `.razor` components.
- **`float`/`double` ban:** Financial amounts, MRP, GST rates, discounts, round-off, and ledger math use `decimal` (C#) and `numeric` (PostgreSQL 17) exclusively.
- **Formatting:** `dotnet format CHANDANALA-CORE.slnx --verify-no-changes --no-restore` exits `0`.
- **Structural invariants:** `./scripts/verify-invariants.ps1` exits `0` (`ModelDrift`, `CatalogInterfaceParity`, `StrayArtifacts`, `NoUtf8Bom`).
- **Tests:** Targeted and full Release xUnit + guardrail tests (`-c Release --no-restore`) pass with zero failures.

### Layer 3 — Database Defense in Depth
- **`FORCE ROW LEVEL SECURITY`:** Every multi-tenant table enforces `ENABLE` + `FORCE ROW LEVEL SECURITY` bound to `app.tenant_id` (preferring regex-guarded UUID casts so invalid strings fail closed to `NULL` / `0` rows).
- **Security-invoker views:** All `analytics.*` and compliance reporting views specify `WITH (security_invoker = true)`.
- **Least-privilege runtime role (`chandanala_app`):** No `SUPERUSER`, no `BYPASSRLS`, no DDL ownership, no `CREATE` on `public`, and no `DELETE` on append-only/configuration tables.
- **Append-only immutability triggers (`tgenabled = 'O'`):** Statutory registers (`schedule_h1_register`, `schedule_x_records`, `ComplianceAuditEvents`), audit logs (`AuditLogs`, `module_toggle_audit_logs`), `docintel.evidence_manifests`, `operations.stock_ledger_entries`, and posted/reversed `finance.journal_entries` + lines are protected at the DB layer with `SET search_path` and `ERRCODE = '55000'`.
- **Network boundary:** Bind `Chandanala.ERP.Web` strictly to loopback (`127.0.0.1:5296`) behind Tailscale Serve/TLS and keep PostgreSQL 17 `listen_addresses` restricted to `localhost`.

### Layer 4 — Four-Plane & Cost Governance (`ΩC → ΩE → ΩA → ΩX`)
- **ΩC (Proposal / AI):** Read-only, schema-validated, gated by `Ai:Enabled`, `DocIntelBudgetGuard`, and `AiUsageLedger`. Zero autonomous supplier creation, SKU creation, stock deduction, or ledger posting.
- **ΩE (Verification):** Pure, zero-dependency deterministic C# validators (`GstinValidator`, `MedicineSkuDraftValidator`, `SaleMathVerifier`, `SplitPaymentValidator`, `PurchaseSummaryAggregator`).
- **ΩA (Approval):** Explicit authenticated human confirmation (`@attribute [Authorize]`, role checks, mandatory `ScheduleConfirmed` / amendment reason).
- **ΩX (Execution):** Server-side RBAC + atomic PostgreSQL transactions sharing one connection/transaction across affected contexts with immutable `AuditLogs` writes.
- **Supply chain & static analysis:** CodeQL/SARIF, Gitleaks secret scanning, Trivy/NuGet vulnerability scanning, and SBOM generation run on every PR.

---

## 2. Mandatory PR Gates Checklist

- [ ] Clean branch/worktree containing only scoped slice files (no unrelated drafts, `bin/`, or `obj/`)
- [ ] `HAS_BOM=False` verified on every created/edited file
- [ ] Zero `@inject (AppDbContext|CoreDbContext|OperationsDbContext)` or `SaveChanges` in touched `.razor` files
- [ ] Zero `float`/`double` in financial/quantity C# logic
- [ ] `dotnet format CHANDANALA-CORE.slnx --verify-no-changes --no-restore` exits `0`
- [ ] `dotnet build src/Chandanala.ERP.Web/Chandanala.ERP.Web.csproj -c Debug --no-restore` exits `0` (required before `verify-invariants.ps1`)
- [ ] `./scripts/verify-invariants.ps1` exits `0`
- [ ] Targeted + Release xUnit tests pass (`0` failures)
- [ ] New SQL migrations are idempotent (`BEGIN; ... COMMIT;`), use `WITH (security_invoker = true)` for views, and apply `FORCE ROW LEVEL SECURITY` + least-privilege grants
- [ ] Secret scan, CodeQL, Trivy/NuGet scan, and SBOM checks pass on GitHub Actions

---

## 3. AI-Coding Failure-Mode Matrix

| Failure Mode | Example Observed | Control / Mitigation |
|---|---|---|
| **Assumed schema/column names** | `core.suppliers` assumed instead of `procurement.suppliers`; `id`/`status` instead of `"Id"`/`"Status"` | Mandatory `BEGIN READ ONLY` `pg_attribute` / `information_schema` inspection before coding or drafting SQL |
| **Mixed uncommitted slices** | Supplier + SKU slices combined in one worktree | Dedicated git worktree per slice; explicit `git add <files>` and `git diff --cached --stat` before committing |
| **Swallowed runtime exceptions** | Bare `catch` in `DocumentUpload.razor` hid `42501: permission denied for schema docintel` | Structured `ILogger.LogError` in UI catch blocks without leaking raw stack traces to users |
| **Hardcoded light/dark colors** | Wrong CSS token `var(--surface-card, #FFFFFF)` and `bg-light`/`bg-white` broke dark mode | Scoped `.razor.css` using canonical `app.css` `--color-*` tokens |
| **Stale pre-tx audit diff** | `StoreSettingsService` read `previousEnabled` outside the write transaction | Read previous value inside the relational transaction from the tracked entity |
| **Non-fail-closed UUID cast** | `NULLIF(...)::uuid` throws `22P02` on malformed non-empty `app.tenant_id` | Regex-guarded `CASE WHEN ... ~* '^[0-9a-f]{8}-...' THEN ...::uuid ELSE NULL END` |
| **Unbounded/excess grants** | `chandanala_app` retained `DELETE` on `core.store_settings` and `AuditLogs_legacy_bak` | Explicit `REVOKE` in migrations + read-only `has_table_privilege` spot-checks |
| **Silent build/type drift** | `GstLineBreakdown` vs `GstBreakdown`, `Proposals` vs `DocumentProposals` | Always verify exact type/DbSet names and run Release build + targeted tests before stopping |

---

## 4. Current Hardening Priorities

1. **Track `MigrationKImmutabilityGuardrailTests.cs`:** Commit the untracked guardrail test verifying `migration_k_immutability_triggers.sql` (`HAS_BOM=False`, `search_path`, `ERRCODE = '55000'`, all 7 targets).
2. **`procurement.suppliers` & `catalog."Medicines"` tenant/uniqueness hardening:** Add `tenant_id`, `FORCE ROW LEVEL SECURITY`, and partial unique indexes on `(tenant_id, upper(trim("Gstin")))` for `procurement.suppliers` and `(tenant_id, normalized_name, pack_size)` for `catalog."Medicines"`.
3. **Apply pending SQL migrations manually as `postgres`:** `migration_l_docintel_app_grants.sql`, `migration_m_docintel_tenant_rls.sql`, `migration_m_statutory_register_amendments.sql`, and `migration_n_purchase_summary_views.sql`.
4. **CI & branch-protection enforcement:** Add lightweight CI steps for forbidden Razor injections, `float`/`double` money bans, SQL/RLS static checks, and `verify-invariants.ps1` (if not already gated) as required checks on `main`.
5. **Network hardening:** Restrict PostgreSQL 17 `listen_addresses` to `'localhost'` and enforce `DefaultInboundAction Block` on Windows Firewall `Private`/`Public` profiles from an elevated shell.
