# Multi-System & Multi-Entity Architecture Specification (MT-0)

- **Status:** Draft Specification (Documentation Only — zero runtime/schema changes)
- **Scope:** Proposed multi-tenant, multi-company, multi-branch hierarchy and `CAP-7` isolation contract
- **Database Topology Decision:** **UNRESOLVED** (see [Database Topology](#database-topology-unresolved))
- **v0.1 Compatibility:** Current single-store v0.1 behavior remains completely unchanged until Slices **MT-1** through **MT-3** are implemented.

---

## 1. Proposed Hierarchy

```text
Platform
  └── Tenant
        └── Company (Legal Entity — GSTIN, fiscal books)
              └── Region (Optional operational grouping)
                    └── Branch (Physical unit / operating location)
                          └── Store (Licensed pharmacy outlet — Drug Licence, retail/wholesale counter ops)
                                └── Godown (Storage location / warehouse / rack-shelf inventory boundary)
                                      └── Counter (POS terminal / billing lane)
```

- **Legal & tax boundary:** `Company` owns legal registration (PAN, primary GSTIN, chart of accounts, statutory books).
- **Licensing boundary:** `Store` owns location-specific Drug Licence numbers and state-specific GSTIN (if operating across states under the same `Company`).
- **Stock boundary:** `Godown` owns physical stock custody (`Batch` / `StockTransaction` quantities).
- **Billing lane boundary:** `Counter` identifies the POS terminal issuing sequential invoices.

---

## 2. Current Repository Baseline

Findings from the read-only audit on `D:\ERP\CHANDANALA-CORE`:

- **Single-store today:** All operational, financial, catalog, procurement, and compliance data operate in a single implicit store with no `TenantId`, `CompanyId`, `BranchId`, `StoreId`, or `GodownId` columns on domain entities.
- **0-byte placeholders:** Only empty placeholder files exist for `Branch` (`src/Chandanala.ERP.Domain/Administration/Branch.cs`, `Administration/Entities/Branch.cs`, and `ReferenceData/Branch.cs`).
- **Missing hierarchy & access entities:** No implemented `Tenant`, `Company`, `Region`, `Branch`, `Store`, `Godown`, `Counter`, or `UserStoreAccess` entities exist.
- **Missing HR/Payroll domain:** No `Employee`, `Attendance`, `Salary`, or `Payroll` entities exist (not even 0-byte placeholders). `Administration.Entities.User` is strictly an authentication/identity record (`Username`, `PasswordHash`, `IsActive`).
- **Caller-supplied `TenantId` risk (`AiFabric`):** `AiUsageRecord` stores a free-text `string TenantId`, and both `IAiUsageRecorder` and `ITokenBudgetGuard` accept `TenantId` as a caller-supplied argument rather than deriving it from authenticated server-side claims.
- **Global query filters & RLS:** Only one EF Core global filter exists in the repository (`HasQueryFilter(x => !x.IsDeleted)` on `MedicineKnowledgeConfiguration`). Zero PostgreSQL `ROW LEVEL SECURITY` policies, zero tenant/store EF query filters, and zero `ICurrentTenant` middleware exist.
- **Invariant script scope:** `scripts/verify-invariants.ps1` currently verifies `ModelDrift`, `CatalogInterfaceParity`, `StrayArtifacts`, and `NoUtf8Bom` only (no RLS or tenant-isolation checks yet).
- **Finance & inventory:** `JournalEntry`, `JournalEntryLine`, `ExpenseEntry`, `Sale`, `Purchase`, and `Batch` carry no legal-entity, branch, store, or godown scope columns.

---

## 3. CAP-7 Isolation Rules

1. **Authenticated server-side scope only:**
   - Introduce `ICurrentTenant` and `ICurrentStore` resolvers populated strictly from verified server-side authentication claims/session state.
   - **Never** trust caller-supplied `TenantId`, `CompanyId`, `BranchId`, or `StoreId` from HTTP payloads, query strings, Blazor form inputs, or service request DTOs.
   - Remove caller-supplied `TenantId` trust in `AiFabric` (`IAiUsageRecorder`, `ITokenBudgetGuard`) as part of **MT-1**.
2. **Defense-in-depth enforcement (Backend + Database):**
   - Application layer authorizes every command/query against the authenticated user's permitted `UserStoreAccess` scope.
   - EF Core applies global query filters keyed on `ICurrentTenant` / `ICurrentStore` so accidental unscoped queries cannot leak rows across tenants or stores.
   - PostgreSQL `ROW LEVEL SECURITY` (RLS) acts as the hard database backstop when the shared-DB or hybrid topology is chosen.
3. **Explicit cross-branch authorization:**
   - Any legitimate cross-branch action (central reporting, consolidated audit, future inter-branch transfer approval) must require an explicit RBAC permission and record an immutable audit receipt identifying the actor, source scope, target scope, reason, and UTC timestamp.
4. **Automated invariant checks:**
   - In **MT-3**, extend `scripts/verify-invariants.ps1` to verify that every tenant-scoped table has both an expected scope column and active RLS policy (fail CI if a new scoped table ships without isolation).

---

## 4. Employee vs. User Separation

- **`Administration.Entities.User` (Identity & Access):** Strictly handles ERP authentication (`Username`, `PasswordHash`, `IsActive`), RBAC roles (`UserRole`), and permitted store/branch scopes (`UserStoreAccess`).
- **`Employee` (HR & Payroll — Slice HR-1):** Strictly models human-resource records (employee code, name, designation, joining/exit dates, attendance logs, salary structures, and branch-allocated payroll).
- **Optional link only:** An `Employee` may carry a nullable `UserId` foreign key only when that staff member requires ERP login. Non-login staff (helpers, delivery staff, cleaners) exist in `Employee` without creating `User` accounts, and service/system accounts can exist in `User` without payroll records.

---

## 5. Legal-Entity Finance & Inventory Rules

- **Legal-entity books (`FinanceDbContext`):** All `JournalEntry`, `JournalEntryLine`, `ExpenseEntry`, `PaymentVoucher`, `ReceiptVoucher`, `CreditNote`, and `DebitNote` records remain strictly scoped per legal entity (`CompanyId`). Cross-company entries are forbidden; inter-company transactions require mirrored due-to/due-from entries in each company's own balanced ledger (`Dr == Cr`).
- **Central visibility, local sellability:** Authorized headquarters users may view stock quantities across all branches of a `Company` for replenishment and reporting. However, a store counter (`Sales.razor`) may **only** allocate and sell `Batch` stock physically located in its own active `Godown` / `Store` scope.
- **Inter-branch transfers excluded from v0.1:** Multi-step inter-branch stock movement (`TransferOut → InTransit → TransferIn`) and branch reconciliation vouchers are explicitly **out of scope for v0.1** and deferred until after **MT-3**.

---

## 6. Database Topology (UNRESOLVED)

> **Decision Status: UNRESOLVED.** Do not hardcode deployment assumptions in domain models or skip `ICurrentTenant` abstractions while this decision remains open.

| Option | Isolation Model | Pros | Trade-offs / Risks |
| :--- | :--- | :--- | :--- |
| **A. Shared DB + PostgreSQL RLS** | Single PostgreSQL database; every scoped table carries `TenantId` with `ENABLE ROW LEVEL SECURITY`. | Lowest operational & migration overhead; simple cross-store/company reporting; aligns directly with current single-DB solution. | Highest blast radius if an RLS policy or bypass role is misconfigured; requires strict `verify-invariants.ps1` enforcement and noisy-neighbor tuning at scale. |
| **B. DB-per-Tenant** | Dedicated PostgreSQL database (or instance) per `Tenant`; connection resolved dynamically from control plane. | Strongest physical isolation, independent backup/restore, per-tenant maintenance windows, simpler regulatory exit/export. | Higher hosting cost and connection-pool pressure; automated migrations must fan out safely across all tenant DBs. |
| **C. Hybrid (Shared Control Plane + Isolated Tenant DBs)** | Shared `Platform` / control-plane DB (tenants, billing, routing, feature flags) + dedicated DBs for enterprise/high-compliance tenants (or regional pools). | Balances small-tenant cost efficiency with strong physical isolation for large/regulated pharmacy chains. | Highest engineering and operational complexity; requires dual deployment/migration pipelines and strict routing tests. |

---

## 7. Implementation Slice Roadmap

| Slice | Scope | Key Deliverables | Schema Impact |
| :--- | :--- | :--- | :--- |
| **MT-0** *(this doc)* | Architecture specification | `docs/architecture/multi-entity-spec.md`; record **UNRESOLVED** DB topology. | None (docs only) |
| **MT-1** | Hierarchy masters & authenticated context | Implement `Tenant`, `Company`, `Region`, `Branch`, `Store`, `Godown`, `Counter` in `CoreDbContext`; seed single default v0.1 hierarchy; add `ICurrentTenant` / `ICurrentStore` backed by auth claims; replace caller-supplied `TenantId` in `AiFabric`. | Additive (`core` schema) |
| **MT-2** | User-to-store access scoping | Add `UserStoreAccess` linking `Administration.User` to permitted `Branch` / `Store` scopes; emit scope claims during sign-in; enforce on authenticated endpoints. | Additive (`core` schema) |
| **MT-3** | Data scoping, filters & RLS | Add nullable `TenantId` / `CompanyId` / `BranchId` / `StoreId` / `GodownId` columns across `Finance`, `Operations`, `Procurement`, `Catalog`, and `Compliance`; backfill to default v0.1 store; tighten to `NOT NULL`; add EF Core global query filters + PostgreSQL RLS policies; extend `scripts/verify-invariants.ps1`. | Phased migration (backfill + `NOT NULL` + RLS) |
| **HR-1** | Separate HR & Payroll context | Add `Employee` (optional nullable `UserId`), `Attendance`, and branch-allocated `Payroll` strictly decoupled from `Administration.User`. | Additive (separate HR schema/context) |
