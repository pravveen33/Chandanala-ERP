-- =============================================================================
-- CHANDANALA CORE — Week 0 Read-Only SQL Audit (verify-week0.sql)
-- Strictly read-only: wrapped in BEGIN READ ONLY ... ROLLBACK.
-- Verified against EF Core configurations / DbContext default schemas:
--   finance.journal_entries, finance.journal_entry_lines
--   operations.stock_ledger_entries
--   catalog."Medicines", catalog."Manufacturer", catalog."PackSizes", catalog."MedicineSchedule"
-- =============================================================================

BEGIN READ ONLY;

-- -----------------------------------------------------------------------------
-- Check 1a: PAYROLL-* Draft Journal Idempotency & Status Summary
-- Expected: row_count = 1 and Status = 'Draft' for every PAYROLL-* voucher.
-- -----------------------------------------------------------------------------
\echo '=== CHECK 1A: PAYROLL-* JOURNAL IDEMPOTENCY & STATUS SUMMARY ==='
SELECT
    je."VoucherNumber",
    je."Status",
    COUNT(*) AS row_count
FROM finance.journal_entries je
WHERE je."VoucherNumber" LIKE 'PAYROLL-%'
GROUP BY je."VoucherNumber", je."Status"
ORDER BY je."VoucherNumber", je."Status";

-- -----------------------------------------------------------------------------
-- Check 1b: PAYROLL-* Failure Gate (expected: 0 rows)
-- -----------------------------------------------------------------------------
\echo '=== CHECK 1B: PAYROLL-* IDEMPOTENCY / STATUS FAILURES (EXPECT 0 ROWS) ==='
SELECT
    je."VoucherNumber",
    je."Status",
    COUNT(*) AS row_count
FROM finance.journal_entries je
WHERE je."VoucherNumber" LIKE 'PAYROLL-%'
GROUP BY je."VoucherNumber", je."Status"
HAVING COUNT(*) > 1 OR je."Status" <> 'Draft'
ORDER BY je."VoucherNumber", je."Status";

-- -----------------------------------------------------------------------------
-- Check 2: PAYROLL-* Journal Double-Entry Balance Check
-- Expected: balance_diff = 0.00 for every PAYROLL-* voucher.
-- -----------------------------------------------------------------------------
\echo '=== CHECK 2: PAYROLL-* JOURNAL BALANCE CHECK (EXPECT balance_diff = 0.00) ==='
SELECT
    je."VoucherNumber",
    je."Status",
    COALESCE(SUM(jl."DebitAmount"), 0.00)  AS total_debit,
    COALESCE(SUM(jl."CreditAmount"), 0.00) AS total_credit,
    COALESCE(SUM(jl."DebitAmount"), 0.00) - COALESCE(SUM(jl."CreditAmount"), 0.00) AS balance_diff
FROM finance.journal_entries je
LEFT JOIN finance.journal_entry_lines jl
    ON jl."JournalEntryId" = je."Id"
WHERE je."VoucherNumber" LIKE 'PAYROLL-%'
GROUP BY je."Id", je."VoucherNumber", je."Status"
ORDER BY je."VoucherNumber";

-- -----------------------------------------------------------------------------
-- Check 3a: Append-Only StockLedgerEntries Grouped by Movement Type
-- -----------------------------------------------------------------------------
\echo '=== CHECK 3A: STOCK LEDGER COUNTS & LATEST TIMESTAMP BY MOVEMENT TYPE ==='
SELECT
    sle."Type" AS movement_type,
    COUNT(*) AS entry_count,
    MAX(sle."CreatedAtUtc") AS latest_created_utc
FROM operations.stock_ledger_entries sle
GROUP BY sle."Type"
ORDER BY sle."Type";

-- -----------------------------------------------------------------------------
-- Check 3b: 15 Most Recent StockLedgerEntries
-- -----------------------------------------------------------------------------
\echo '=== CHECK 3B: 15 MOST RECENT STOCK LEDGER ENTRIES ==='
SELECT
    sle."EntryId",
    sle."Type" AS movement_type,
    sle."ProductId",
    sle."BatchNumber",
    sle."TabletsPerStrip",
    sle."DeltaTablets",
    sle."ReferenceDocNo",
    sle."CreatedAtUtc"
FROM operations.stock_ledger_entries sle
ORDER BY sle."CreatedAtUtc" DESC, sle."EntryId" DESC
LIMIT 15;

-- -----------------------------------------------------------------------------
-- Check 4a: Medicine Channel Flags & Normalized Schedule Counts
-- -----------------------------------------------------------------------------
\echo '=== CHECK 4A: MEDICINE CHANNEL FLAGS & SCHEDULE COUNTS ==='
SELECT
    m."AllowRetailSale",
    m."AllowDistributionSale",
    COALESCE(NULLIF(UPPER(BTRIM(ms."Name")), ''), 'NON-SCHEDULED') AS normalized_schedule,
    COUNT(*) AS medicine_count
FROM catalog."Medicines" m
LEFT JOIN catalog."MedicineSchedule" ms
    ON ms."Id" = m."MedicineScheduleId"
GROUP BY
    m."AllowRetailSale",
    m."AllowDistributionSale",
    COALESCE(NULLIF(UPPER(BTRIM(ms."Name")), ''), 'NON-SCHEDULED')
ORDER BY
    m."AllowRetailSale" DESC,
    m."AllowDistributionSale" DESC,
    normalized_schedule;

-- -----------------------------------------------------------------------------
-- Check 4b: Up to 20 Medicines Missing PackSize (NULL or Quantity <= 1)
-- Relevant to Counter Sale (Loose Tabs) strip-to-tablet splitting.
-- -----------------------------------------------------------------------------
\echo '=== CHECK 4B: UP TO 20 MEDICINES MISSING PACK SIZE (NULL OR QTY <= 1) ==='
SELECT
    m."MedicineCode",
    m."BrandName",
    m."HsnCode",
    ps."DisplayName" AS pack_size,
    ps."Quantity" AS pack_quantity,
    m."AllowRetailSale",
    m."AllowDistributionSale"
FROM catalog."Medicines" m
LEFT JOIN catalog."PackSizes" ps
    ON ps."Id" = m."PackSizeId"
WHERE m."PackSizeId" IS NULL
   OR ps."Id" IS NULL
   OR ps."Quantity" <= 1
ORDER BY m."BrandName", m."MedicineCode"
LIMIT 20;

-- -----------------------------------------------------------------------------
-- Check 5a: Duplicate Manufacturers by Trimmed Lowercase Name (expect 0 rows)
-- -----------------------------------------------------------------------------
\echo '=== CHECK 5A: DUPLICATE MANUFACTURERS BY NAME (EXPECT 0 ROWS) ==='
SELECT
    LOWER(BTRIM(mf."Name")) AS normalized_name,
    COUNT(*) AS duplicate_count
FROM catalog."Manufacturer" mf
WHERE mf."Name" IS NOT NULL AND BTRIM(mf."Name") <> ''
GROUP BY LOWER(BTRIM(mf."Name"))
HAVING COUNT(*) > 1
ORDER BY normalized_name;

-- -----------------------------------------------------------------------------
-- Check 5b: Duplicate Manufacturers by Trimmed Uppercase Code (expect 0 rows)
-- -----------------------------------------------------------------------------
\echo '=== CHECK 5B: DUPLICATE MANUFACTURERS BY CODE (EXPECT 0 ROWS) ==='
SELECT
    UPPER(BTRIM(mf."Code")) AS normalized_code,
    COUNT(*) AS duplicate_count
FROM catalog."Manufacturer" mf
WHERE mf."Code" IS NOT NULL AND BTRIM(mf."Code") <> ''
GROUP BY UPPER(BTRIM(mf."Code"))
HAVING COUNT(*) > 1
ORDER BY normalized_code;

ROLLBACK;
