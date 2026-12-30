# CHANDANALA CORE — Week 0 Sign-Off Report

- **Date:** `2026-12-30`
- **Branch / Commit:** `main` @ `415899e` (synced with `origin/main`)
- **CodeQL Open Alerts:** `N/A`

## Verification Summary

| Check | Command | Exit Code | Result |
|---|---|---:|---|
| Release Build | `dotnet build "CHANDANALA-CORE.slnx" -c Release --no-restore --nologo` | `0` | Build succeeded — 0 Warning(s), 0 Error(s) |
| Test Suite | `dotnet test "CHANDANALA-CORE.slnx" -c Release --no-build --nologo` | `0` | **631 / 631 passed** (Conformance: 36, Domain: 225, Application: 227, Infrastructure: 51, Web: 92) |
| Structural Invariants | `pwsh -NoProfile -File "./scripts/verify-invariants.ps1"` | `0` | All `ENG-INVARIANTS-001` checks passed (6 DbContexts, 14 Catalog DbSets, 0 stray artifacts, UTF-8 no BOM) |
| Code Formatting | `dotnet format "CHANDANALA-CORE.slnx" --verify-no-changes` | `0` | Clean |

## Week 0 Gate Status

| Gate | Status | Evidence / Notes |
|---|---|---|
| CI & Baseline | PASS | `BUILD_EXIT=0`, `TEST_EXIT=0` (631/631), `INVARIANTS_EXIT=0`, `FORMAT_EXIT=0` on `main @ 415899e`; CodeQL alerts: `N/A` |
| RBAC & Isolation | PASS | Bootstrap-only Owner signup lock (`pg_advisory_xact_lock`), `SameSiteMode.Strict` cookies, `AddCascadingAuthenticationState()`, role-gated nav |
| Medicines & Auto-Fill | PASS | Channel toggles & filters (`#187`), inline Manufacturer Auto-Add (`#190`), `RaintechProductCatalogDraftMapper` (`#191`, `#193`), debounced dropdown in `Medicines.razor` (`#192`), config-driven DI (`#194`) |
| Sales, FEFO & Compliance | PASS | Retail/distribution channel guard & retail-sellable FEFO isolation (`#178`, `#183`), A5-landscape invoice print template (`#167`) |
| Inventory & StockLedger | PASS | `StockLedgerEntry` wired (`#176`), `InventoryLocation` hierarchy (`#177`), `StockReservation` (`#180`), `StockTransfer` (`#181`), `StockCount` (`#182`), append-only posting (`#185`) |
| HR & Payroll Drafts | PASS | `Employee`, `AttendanceRecord`, `SalaryRun`, `SalarySlip` (`#184`), draft-only `SalaryJournalDraftService` (`#188`) |
| SQL Audit (`verify-week0.sql`) | [x] PASS | Read-only run against `localhost:5432/chandanala_erp` (`PSQL_EXIT=0`, `BEGIN READ ONLY … ROLLBACK`). Checks 1B, 2, 5A/5B passed with 0 failures/imbalances/duplicates; tables are currently empty (0 rows) pending live/seed data |
| Raintech ExportPath | LOCAL CONFIGURED | Configured locally in `src/Chandanala.ERP.Web/appsettings.Development.json` (`D:\Raintech-Recovery\YearWiseArchives`); **not gitignored — do not stage or commit** |

## SQL Audit Summary (`verify-week0.sql`)

- **Target:** `localhost:5432/chandanala_erp` (read-only transaction `BEGIN READ ONLY … ROLLBACK`, `PSQL_EXIT=0`, credentials read in memory only)
- **Check 1A & 1B (`finance.journal_entries`):** PASS — `0` `PAYROLL-*` vouchers, `0` failure rows (`COUNT(*) > 1 OR Status <> 'Draft'`).
- **Check 2 (`finance.journal_entry_lines`):** PASS — `0` `PAYROLL-*` rows; `0` balance mismatches.
- **Check 3A & 3B (`operations.stock_ledger_entries`):** PASS (empty) — `0` entries across all movement types (`SaleLooseTablet` not yet present on local DB).
- **Check 4A & 4B (`catalog."Medicines"`):** PASS (empty) — `0` medicine rows; `0` medicines missing `PackSize`.
- **Check 5A & 5B (`catalog."Manufacturer"`):** PASS — `0` duplicate rows on normalized trimmed `Name` and uppercase trimmed `Code`.

> **Note:** Local `chandanala_erp` currently has empty transactional/catalog tables. Re-run `verify-week0.sql` after seeding or importing live data to verify populated `PAYROLL-*` drafts, `SaleLooseTablet` entries, and `PackSize` coverage.

## Raintech `Purchase_Details.csv` Header Audit (Headers Only)

- **Mapped & present (FY2023-24 through FY2026-27):** `ProductID`, `ProductName`, `CGSTPer`, `SGSTPer`, `IGSTPer`
- **FY2022-23 note:** No `ProductName` column (uses `PInv` instead of `InvoiceNo`).
- **FY2021-22 note:** No `Purchase_Details.csv` present.
- **Catalog fields absent from `Purchase_Details.csv` (safely left `null`):** `HsnCode`, `ManufacturerName`, `PackSize`.
- **Transactional / non-catalog columns not mapped by `RaintechProductCatalogDraftMapper`:** `SP_ID`, `StockID`, `InvoiceNo`/`PInv`, `PurchaseDate`, `BatchNo`, `Qty`, `FreeQty`, `MRP`, `Price`, `CGSTAmt`, `SGSTAmt`, `IGSTAmt`, `DiscountPer`, `DiscountAmt`, `SalesRate`, `TotalAmount`, `MfgDate`, `ExpiryDate`, `PTax`, `OPRate`.
