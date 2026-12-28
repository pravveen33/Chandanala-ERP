# Multi-System ERP & Inventory Integration Specification

- **Status:** Draft Specification (Documentation Only — zero runtime/schema changes)
- **Companion Spec:** [multi-entity-spec.md](multi-entity-spec.md) (Slice **MT-0**)
- **Raintech Integration Status:** **`UNVERIFIED`** (decoupled, optional; gated by `RAINTECH-INTEGRATION-QUAL-001`)
- **v0.1 Compatibility:** Existing single-store v0.1 behavior remains unchanged. Nothing proposed in this specification is claimed as implemented unless explicitly marked as built in the status register.

---

## 1. One ERP Engine & Shared Authority Path

- **Single authority across Retail/B2C and Wholesale/B2B:** Both retail counter billing and wholesale/B2B billing must execute through **one** canonical ERP engine and shared authority path (`OperationsDbContext` + `CatalogDbContext` + `FinanceDbContext` + `ComplianceDbContext`).
- **Deterministic policy enforcement:** Price, discount authorization, credit limits, GST calculation, and FEFO stock availability are evaluated strictly by deterministic ERP domain services—**never** by AI suggestions, OCR drafts, or unvalidated external system payloads.
- **Channel parity without duplicate logic:** Retail and Wholesale may expose different UI ergonomics (counter speed vs. credit/bulk terms), but invoice numbering, stock deduction, statutory drug checks, and GL posting share the exact same domain invariants.

---

## 2. Target B2B / Wholesale Workflow

Proposed end-to-end B2B lifecycle (future implementation slices; **NOT** yet fully built as a single state machine):

```text
Quotation
  → Customer PO
    → Sales Order
      → Price & Credit Validation
        → Stock Availability Check
          → Batch Allocation (FEFO)
            → Picking & Dispatch
              → GST Invoice
                → Customer Ledger (AR 1200)
                  → Payment / Collection
```

- **Credit & compliance gates:** Wholesale orders must validate customer GSTIN/Drug Licence status, outstanding AR (`1200`) balance against credit limit, and statutory drug schedules before invoice release.
- **Auditability:** Every transition from Quotation through Collection retains source-document links and server-derived actor metadata.

---

## 3. Multi-System Integration Hub & Canonical Identity

- **Anti-corruption adapters:** All external ERP, POS, distributor, or accounting integrations connect exclusively through explicit anti-corruption adapters—external schemas and semantics never leak into CHANDANALA domain entities.
- **Canonical CHANDANALA IDs:** Every product, batch, customer, supplier, and voucher carries a single canonical CHANDANALA `Guid` primary key.
- **External IDs as cross-references only:** External system identifiers (e.g., third-party SKU codes, distributor item IDs, legacy invoice numbers) are stored strictly in cross-reference mapping tables (`SourceSystem`, `ExternalId`, `CanonicalEntityType`, `CanonicalId`).
- **No silent auto-merging:** Ambiguous matches on products, manufacturers, or batches must be queued for explicit human review—never auto-merged by name similarity or heuristic guesses.

---

## 4. Consolidated Visibility ≠ Physical Stock Pooling

- **Read visibility across locations:** Authorized central/HQ users may inspect consolidated inventory across stores, branches, and godowns.
- **No silent physical pooling:** Viewing remote stock does **not** make it sellable at a local counter. Local billing (`Sales.razor`) may allocate only from physically resident, active, unreserved, non-expired stock in the local `Store` / `Godown` scope.
- **Mandatory provenance fields on every consolidated inventory view:**
  - `SourceSystem` / source identity
  - Canonical CHANDANALA `MedicineId` / `MedicineCode`
  - `BranchId` / `StoreId` / `GodownId`
  - `BatchNumber` and `ExpiryDate`
  - Available, reserved, and eligible quantity
  - `BatchStatus` (`Active` / `Quarantined` / `Recalled` / `Blocked`)
  - Last sync / observation timestamp (UTC)
  - Reconciliation evidence reference (source snapshot or document hash)
- **Inter-branch transfers:** Multi-step movement (`TransferOut → InTransit → TransferIn`) remains excluded from v0.1 (aligned with `multi-entity-spec.md`).

---

## 5. Raintech Integration Policy (`UNVERIFIED`)

- **Classification:** Raintech is classified as **`UNVERIFIED`**, **decoupled**, and **optional**. CHANDANALA CORE must never take a runtime or schema dependency on Raintech.
- **Mandatory qualification gate (`RAINTECH-INTEGRATION-QUAL-001`):** Before any production integration is enabled, a formal qualification dossier must verify:
  1. Official, documented, supported API or export contract (no reverse engineering).
  2. Read/write permissions, authentication, and rate-limit behavior.
  3. Canonical SKU/batch mapping accuracy with zero silent collisions.
  4. Idempotent replay, failure quarantine, and rollback behavior.
  5. Reconciliation proof matching opening/closing stock and tax totals.
- **Prohibited practices:** Undocumented scraping, direct database table extraction, or bypassing Raintech access controls are strictly prohibited.

---

## 6. Historical Status Register

Separates user constraints, preferences, prior proposals, and **actual repository implementation status** as of `origin/main @ 44dc159`:

| Item | Classification | Actual Repo Status |
| :--- | :--- | :--- |
| Deterministic ERP authority over AI/external payloads | `USER_CONSTRAINT` | **Enforced** for `DocIntel` / `AiFabric` handoff and `Sales`/`Purchases` GL posting. |
| Single unified `FinanceDbContext` GL across modules | `USER_CONSTRAINT` | **Built** for Expenses, Commitments, Settlements, Notes, Sales (#126), and Purchases (#135/#137). |
| No undocumented/direct DB extraction from Raintech | `USER_CONSTRAINT` | **Policy recorded** here; no Raintech adapter exists. |
| One engine across Retail/B2C and Wholesale/B2B | `USER_PREFERENCE` | **Partial** — Retail POS built (`Sales.razor`); full B2B `Quotation → PO → SO → Dispatch` state machine **NOT built**. |
| Canonical product codes & duplicate review | `USER_PREFERENCE` | **Built** — PE-2 (`ProductCodeSequence` + `MedicineDuplicateDetector`, #128). |
| Accurate cost & unit snapshots for margin statements | `USER_PREFERENCE` | **Built** — SS-1 (#133) + SS-2 (`CostRateSnapshot`, `SoldUnitLabel`, `ConversionFactor`, #139). |
| Anti-corruption integration hub & cross-reference tables | Prior assistant proposal | **NOT built** (spec only). |
| Consolidated multi-branch stock visibility with provenance | Prior assistant proposal | **NOT built** (depends on MT-1..MT-3 in `multi-entity-spec.md`). |
| Raintech adapter (`RAINTECH-INTEGRATION-QUAL-001`) | Prior assistant proposal | **`UNVERIFIED` / NOT built** (optional, gated). |
