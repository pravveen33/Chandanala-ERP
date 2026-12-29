# File Separation Rules: Retail Inventory, Distribution Orders & Organization

> **Status:** Active convention for all new features and future slices in `CHANDANALA-CORE`.
> **Scope:** Applies to every newly created file across `Domain`, `Application`, `Infrastructure`, `Web`, `Tests`, and exported/staged data files. Existing merged files are **not** retroactively refactored unless explicitly requested.

## Core Rule

Always create and maintain separate files for these three concerns — **never mix them in a single file**:

1. **Retail Inventory** (`RetailInventory` / `Inventory/Retail/...`)
   - Counter / B2C stock, strip-to-tablet conversions, FEFO batch selection, retail shelf/rack stock, near-expiry retail reports, and retail stock adjustments.
2. **Distribution Orders** (`DistributionOrders` / `Distribution/Orders/...`)
   - B2B / wholesale quotations, customer POs, sales orders, bulk batch allocation, picking/dispatch, trade credit checks, and wholesale order drafts.
3. **Organization-Wise Files** (`Organizations/{OrgCode}/...` or `Core/Organization/...`)
   - Organization profile, drug licences (20B/21B), GSTIN/PAN, legal-entity accounting books, store/branch/godown configs, and per-organization staged/exported CSV/PDF/JSON artifacts.

## Folder Convention (New Files Only)

```text
src/Chandanala.ERP.Domain/
├── RetailInventory/          # Retail/B2C stock, strip-tablet math, retail adjustments
├── DistributionOrders/       # Wholesale/B2B orders, dispatch, trade allocation
└── Organizations/            # Per-organization profile, licences, entity boundaries

src/Chandanala.ERP.Application/
├── RetailInventory/
├── DistributionOrders/
└── Organizations/

src/Chandanala.ERP.Web/Components/Pages/
├── RetailInventory/
├── DistributionOrders/
└── Organizations/

tests/
└── (mirror the same separation per test project)
```

## Data / Export / Staging Files

When generating CSV, Excel, PDF, backup, or reconciliation staging files:
- Organize output **by Organization first**, then **separate Retail Inventory and Distribution Orders** into distinct files/folders:
  ```text
  <Root>/<OrganizationCode>/
  ├── RetailInventory/
  └── DistributionOrders/
  ```
- Never combine multiple organizations into a single mutable file.
- Never mix retail counter inventory exports with wholesale distribution order exports in the same file.

## Storage Mirroring (Local, Docker, Google Drive & Google Cloud)

Apply the **exact same** Organization → Domain hierarchy across every storage target so backups, syncs, and recovery scripts stay 1-to-1 consistent:

| Environment | Base Path / Root | Layout |
| :--- | :--- | :--- |
| **Local Disk** | `D:\ERP-Data\` (outside repo & `wwwroot`) | `<OrgCode>/RetailInventory/`, `<OrgCode>/DistributionOrders/`, `<OrgCode>/Organization/` |
| **Docker Volumes** | Separate named volumes or mount prefixes under `/data/` | `/data/<OrgCode>/RetailInventory/`, `/data/<OrgCode>/DistributionOrders/`, `/data/<OrgCode>/Organization/` |
| **Google Drive** | `CHANDANALA-ERP/` shared root folder | `CHANDANALA-ERP/<OrgCode>/RetailInventory/`, `DistributionOrders/`, `Organization/` |
| **Google Cloud (GCS)** | `gs://<bucket-name>/` (per-env bucket: `dev`/`staging`/`prod`) | `gs://<bucket>/<env>/<OrgCode>/RetailInventory/`, `DistributionOrders/`, `Organization/` |

- Never store credentials, service-account JSON keys, or `.env` files inside synced Google Drive folders or GCS data prefixes.
- Keep `RetailInventory` and `DistributionOrders` backups independently restorable per organization.

## Enforcement Checklist for New PRs

- [ ] No new file mixes Retail Inventory and Distribution Orders logic or DTOs.
- [ ] No new file mixes data across multiple organizations without explicit read-only aggregation labeling.
- [ ] Shared deterministic primitives (e.g., `StripStockMath`, `FefoBatchSelector`, `InvoiceSequence`) stay pure and domain-neutral rather than embedding org-specific state.
- [ ] All created/modified files are saved as UTF-8 without BOM (`HAS_BOM=False`).
