-- =============================================================================
-- CHANDANALA CORE — Idempotent In-Place Raintech Supplier Enrichment
-- Safe Default: ROLLBACK (dry-run). Pass `-v apply=1` ONLY with explicit -Apply.
--
-- Expected CSV columns (loaded via Invoke-SupplierEnrichment.ps1):
--   supplier_code,supplier_name,gstin,drug_license_number,city
--
-- Guarantees:
--   - Zero INSERTs, zero DELETEs
--   - Immutable "Id" and "SupplierCode"
--   - Never touches procurement.purchases
--   - Malformed GSTINs (non-empty, length <> 15) are flagged and skipped
--   - Placeholder-first update for "SupplierName" ('Raintech Supplier %' or blank)
-- =============================================================================

\set ON_ERROR_STOP on
\if :{?apply}
\else
  \set apply 0
\endif

BEGIN;

CREATE TEMP TABLE tmp_supplier_enrichment (
    supplier_code       text NOT NULL,
    supplier_name       text,
    gstin               text,
    drug_license_number text,
    city                text
) ON COMMIT DROP;

\copy pg_temp.tmp_supplier_enrichment (supplier_code, supplier_name, gstin, drug_license_number, city) FROM '__CSV_FILE__' WITH (FORMAT csv, HEADER true, ENCODING 'UTF8')

\echo '=== PREVIEW 1: UNMATCHED RT-SUP-* IN CSV (NEVER INSERTED) ==='
SELECT t.supplier_code, t.supplier_name
FROM pg_temp.tmp_supplier_enrichment t
LEFT JOIN procurement.suppliers s
    ON UPPER(BTRIM(s."SupplierCode")) = UPPER(BTRIM(t.supplier_code))
WHERE s."Id" IS NULL
ORDER BY t.supplier_code;

\echo '=== PREVIEW 2: MALFORMED GSTIN (LENGTH <> 15, SKIPPED) ==='
SELECT t.supplier_code, t.gstin, LENGTH(BTRIM(t.gstin)) AS gstin_len
FROM pg_temp.tmp_supplier_enrichment t
WHERE t.gstin IS NOT NULL
  AND BTRIM(t.gstin) <> ''
  AND LENGTH(BTRIM(t.gstin)) <> 15
ORDER BY t.supplier_code;

\echo '=== PREVIEW 3: IN-PLACE CHANGES (OLD -> NEW) ==='
WITH normalized AS (
    SELECT
        UPPER(BTRIM(t.supplier_code)) AS supplier_code,
        NULLIF(BTRIM(t.supplier_name), '') AS new_name,
        CASE
            WHEN t.gstin IS NOT NULL AND LENGTH(BTRIM(t.gstin)) = 15 THEN UPPER(BTRIM(t.gstin))
            ELSE NULL
        END AS new_gstin,
        NULLIF(BTRIM(t.drug_license_number), '') AS new_dl,
        NULLIF(BTRIM(t.city), '') AS new_city
    FROM pg_temp.tmp_supplier_enrichment t
)
SELECT
    s."SupplierCode",
    s."SupplierName" AS old_name,
    CASE
        WHEN n.new_name IS NOT NULL AND (s."SupplierName" LIKE 'Raintech Supplier %' OR BTRIM(s."SupplierName") = '')
            THEN n.new_name
        ELSE s."SupplierName"
    END AS resolved_name,
    s."Gstin" AS old_gstin,
    COALESCE(n.new_gstin, s."Gstin") AS resolved_gstin,
    s."DrugLicenseNumber" AS old_dl,
    COALESCE(n.new_dl, s."DrugLicenseNumber") AS resolved_dl,
    s."City" AS old_city,
    COALESCE(n.new_city, s."City") AS resolved_city
FROM procurement.suppliers s
JOIN normalized n
    ON UPPER(BTRIM(s."SupplierCode")) = n.supplier_code
WHERE (
    (n.new_name IS NOT NULL AND (s."SupplierName" LIKE 'Raintech Supplier %' OR BTRIM(s."SupplierName") = '') AND s."SupplierName" IS DISTINCT FROM n.new_name)
    OR (n.new_gstin IS NOT NULL AND s."Gstin" IS DISTINCT FROM n.new_gstin)
    OR (n.new_dl IS NOT NULL AND s."DrugLicenseNumber" IS DISTINCT FROM n.new_dl)
    OR (n.new_city IS NOT NULL AND s."City" IS DISTINCT FROM n.new_city)
)
ORDER BY s."SupplierCode";

\echo '=== APPLYING IN-PLACE UPDATE (IS DISTINCT FROM) ==='
WITH normalized AS (
    SELECT
        UPPER(BTRIM(t.supplier_code)) AS supplier_code,
        NULLIF(BTRIM(t.supplier_name), '') AS new_name,
        CASE
            WHEN t.gstin IS NOT NULL AND LENGTH(BTRIM(t.gstin)) = 15 THEN UPPER(BTRIM(t.gstin))
            ELSE NULL
        END AS new_gstin,
        NULLIF(BTRIM(t.drug_license_number), '') AS new_dl,
        NULLIF(BTRIM(t.city), '') AS new_city
    FROM pg_temp.tmp_supplier_enrichment t
)
UPDATE procurement.suppliers s
SET
    "SupplierName" = CASE
        WHEN n.new_name IS NOT NULL AND (s."SupplierName" LIKE 'Raintech Supplier %' OR BTRIM(s."SupplierName") = '')
            THEN n.new_name
        ELSE s."SupplierName"
    END,
    "Gstin" = COALESCE(n.new_gstin, s."Gstin"),
    "DrugLicenseNumber" = COALESCE(n.new_dl, s."DrugLicenseNumber"),
    "City" = COALESCE(n.new_city, s."City")
FROM normalized n
WHERE UPPER(BTRIM(s."SupplierCode")) = n.supplier_code
  AND (
      (n.new_name IS NOT NULL AND (s."SupplierName" LIKE 'Raintech Supplier %' OR BTRIM(s."SupplierName") = '') AND s."SupplierName" IS DISTINCT FROM n.new_name)
      OR (n.new_gstin IS NOT NULL AND s."Gstin" IS DISTINCT FROM n.new_gstin)
      OR (n.new_dl IS NOT NULL AND s."DrugLicenseNumber" IS DISTINCT FROM n.new_dl)
      OR (n.new_city IS NOT NULL AND s."City" IS DISTINCT FROM n.new_city)
  );

\echo '=== POST-CHECK SNAPSHOT ==='
SELECT
    (SELECT COUNT(*) FROM procurement.suppliers) AS total_suppliers,
    (SELECT COUNT(*) FROM procurement.suppliers WHERE "SupplierName" LIKE 'Raintech Supplier %') AS placeholder_names,
    (SELECT COUNT(*) FROM procurement.purchases) AS total_purchases,
    (SELECT COUNT(*) FROM procurement.purchases p LEFT JOIN procurement.suppliers s ON s."Id" = p."SupplierId" WHERE s."Id" IS NULL) AS orphan_purchases;

\if :apply
  \echo '=== TRANSACTION RESULT: COMMIT ==='
  COMMIT;
\else
  \echo '=== TRANSACTION RESULT: ROLLBACK (DRY-RUN) ==='
  ROLLBACK;
\endif
