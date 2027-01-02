-- Migration N (analytics): Supplier-wise Daily Purchase Summary View (Gross, Returns, Expiry Debit Notes, Net)
--
-- Verified live schema (chandanala_erp, BEGIN READ ONLY):
--   - procurement.purchases (3,235 rows, all "Status" = 'Completed'):
--       "Id", "SupplierId", "InvoiceDate" (date), "Subtotal", "DiscountAmount",
--       "GstAmount", "RoundOff", "GrandTotal", "Status"
--   - procurement.suppliers: "Id", "SupplierName", "Gstin"
--   - procurement.purchase_returns (0 rows live):
--       "Id", "SupplierId", "ReturnDate" (date), "TotalAmount" (numeric), "Status" (varchar), "Reason" (varchar)
--       Posted statuses: 'Approved', 'Completed' (excludes Draft, PendingApproval, Cancelled).
--       Note: table has no separate taxable/CGST/SGST/IGST columns, so return_taxable = ABS("TotalAmount")
--       with return_cgst/sgst/igst = 0.00 until tax-split columns are added.
--   - finance.debit_notes (0 rows live):
--       "Id", "SupplierId", "NoteDate" (date), "TotalAmount" (numeric), "DocumentCategory" (varchar),
--       "Status" (varchar), "Reason" (varchar)
--       Posted statuses: 'Approved', 'PendingSettlement', 'PartiallySettled', 'Completed'.
--       DocumentCategory enum: 'InternalCommercial', 'GstStatutory'.
--       Includes expiry debit notes (excluding internal 'QuarantineWriteOff' and Draft/Cancelled).
--       Note: table has no separate taxable/CGST/SGST/IGST columns, so expiry_taxable = ABS("TotalAmount")
--       with expiry_cgst/sgst/igst = 0.00 until tax-split columns are added.
--   - Tenant isolation: none of procurement.purchases, procurement.purchase_returns, or finance.debit_notes
--     have tenant_id yet; view emits regex-guarded app.tenant_id and fails closed (0 rows) when unset.
--
-- Safety:
--   - Additive, idempotent, wrapped in BEGIN; ... COMMIT;.
--   - WITH (security_invoker = true) enforced.
--   - Grants SELECT ONLY to chandanala_app (no INSERT/UPDATE/DELETE).
--   - DRAFT ONLY: apply as postgres after review.

BEGIN;

CREATE SCHEMA IF NOT EXISTS analytics;

CREATE OR REPLACE VIEW analytics.v_purchase_summary_supplier_daily
WITH (security_invoker = true) AS
WITH tenant_ctx AS (
    SELECT CASE
        WHEN current_setting('app.tenant_id', true) ~* '^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$'
            THEN current_setting('app.tenant_id', true)::uuid
        ELSE NULL::uuid
    END AS tenant_id
),
movements AS (
    -- a) Posted Purchase Invoices
    SELECT
        tc.tenant_id,
        p."InvoiceDate" AS doc_date,
        p."SupplierId" AS supplier_id,
        1::int AS purchase_bill_count,
        ROUND(p."Subtotal" - p."DiscountAmount", 2)::numeric(18,2) AS gross_taxable,
        ROUND(p."GstAmount" / 2.0, 2)::numeric(18,2) AS gross_cgst,
        ROUND(p."GstAmount" - ROUND(p."GstAmount" / 2.0, 2), 2)::numeric(18,2) AS gross_sgst,
        0.00::numeric(18,2) AS gross_igst,
        ROUND(p."RoundOff", 2)::numeric(18,2) AS gross_round_off,
        ROUND(p."GrandTotal", 2)::numeric(18,2) AS gross_total,
        0::int AS return_note_count,
        0.00::numeric(18,2) AS return_taxable,
        0.00::numeric(18,2) AS return_cgst,
        0.00::numeric(18,2) AS return_sgst,
        0.00::numeric(18,2) AS return_igst,
        0.00::numeric(18,2) AS return_total,
        0::int AS expiry_note_count,
        0.00::numeric(18,2) AS expiry_taxable,
        0.00::numeric(18,2) AS expiry_cgst,
        0.00::numeric(18,2) AS expiry_sgst,
        0.00::numeric(18,2) AS expiry_igst,
        0.00::numeric(18,2) AS expiry_total
    FROM procurement.purchases p
    CROSS JOIN tenant_ctx tc
    WHERE tc.tenant_id IS NOT NULL
      AND p."Status" = 'Completed'

    UNION ALL

    -- b) Posted Regular (non-expiry) Purchase Returns (wrapped in ABS to prevent double-negation)
    SELECT
        tc.tenant_id,
        pr."ReturnDate" AS doc_date,
        pr."SupplierId" AS supplier_id,
        0::int AS purchase_bill_count,
        0.00::numeric(18,2),
        0.00::numeric(18,2),
        0.00::numeric(18,2),
        0.00::numeric(18,2),
        0.00::numeric(18,2),
        0.00::numeric(18,2),
        1::int AS return_note_count,
        ROUND(ABS(pr."TotalAmount"), 2)::numeric(18,2) AS return_taxable,
        0.00::numeric(18,2) AS return_cgst,
        0.00::numeric(18,2) AS return_sgst,
        0.00::numeric(18,2) AS return_igst,
        ROUND(ABS(pr."TotalAmount"), 2)::numeric(18,2) AS return_total,
        0::int AS expiry_note_count,
        0.00::numeric(18,2),
        0.00::numeric(18,2),
        0.00::numeric(18,2),
        0.00::numeric(18,2),
        0.00::numeric(18,2)
    FROM procurement.purchase_returns pr
    CROSS JOIN tenant_ctx tc
    WHERE tc.tenant_id IS NOT NULL
      AND pr."Status" IN ('Approved', 'Completed')
      AND NOT (pr."Reason" ILIKE '%expir%' OR pr."Reason" ILIKE '%quarantine%')

    UNION ALL

    -- c) Posted Expiry Debit Notes (excludes internal QuarantineWriteOff and unposted drafts; wrapped in ABS)
    SELECT
        tc.tenant_id,
        dn."NoteDate" AS doc_date,
        dn."SupplierId" AS supplier_id,
        0::int AS purchase_bill_count,
        0.00::numeric(18,2),
        0.00::numeric(18,2),
        0.00::numeric(18,2),
        0.00::numeric(18,2),
        0.00::numeric(18,2),
        0.00::numeric(18,2),
        0::int AS return_note_count,
        0.00::numeric(18,2),
        0.00::numeric(18,2),
        0.00::numeric(18,2),
        0.00::numeric(18,2),
        0.00::numeric(18,2),
        1::int AS expiry_note_count,
        ROUND(ABS(dn."TotalAmount"), 2)::numeric(18,2) AS expiry_taxable,
        0.00::numeric(18,2) AS expiry_cgst,
        0.00::numeric(18,2) AS expiry_sgst,
        0.00::numeric(18,2) AS expiry_igst,
        ROUND(ABS(dn."TotalAmount"), 2)::numeric(18,2) AS expiry_total
    FROM finance.debit_notes dn
    CROSS JOIN tenant_ctx tc
    WHERE tc.tenant_id IS NOT NULL
      AND dn."Status" IN ('Approved', 'PendingSettlement', 'PartiallySettled', 'Completed')
      AND dn."DocumentCategory" IN ('GstStatutory', 'InternalCommercial')
      AND dn."Reason" ILIKE '%expir%'
      AND dn."Reason" NOT ILIKE '%QuarantineWriteOff%'
)
SELECT
    m.tenant_id,
    m.doc_date,
    date_trunc('month', m.doc_date)::date AS doc_month,
    CASE
        WHEN EXTRACT(MONTH FROM m.doc_date)::int >= 4
            THEN EXTRACT(YEAR FROM m.doc_date)::int::text || '-' ||
                 LPAD(((EXTRACT(YEAR FROM m.doc_date)::int + 1) % 100)::text, 2, '0')
        ELSE (EXTRACT(YEAR FROM m.doc_date)::int - 1)::text || '-' ||
             LPAD((EXTRACT(YEAR FROM m.doc_date)::int % 100)::text, 2, '0')
    END AS financial_year,
    EXTRACT(YEAR FROM m.doc_date)::int AS calendar_year,
    m.supplier_id,
    COALESCE(s."SupplierName", 'Unknown Supplier') AS supplier_name,
    s."Gstin" AS supplier_gstin,
    SUM(m.purchase_bill_count)::int AS purchase_bill_count,
    ROUND(SUM(m.gross_taxable), 2)::numeric(18,2) AS gross_taxable,
    ROUND(SUM(m.gross_cgst), 2)::numeric(18,2) AS gross_cgst,
    ROUND(SUM(m.gross_sgst), 2)::numeric(18,2) AS gross_sgst,
    ROUND(SUM(m.gross_igst), 2)::numeric(18,2) AS gross_igst,
    ROUND(SUM(m.gross_round_off), 2)::numeric(18,2) AS gross_round_off,
    ROUND(SUM(m.gross_total), 2)::numeric(18,2) AS gross_total,
    SUM(m.return_note_count)::int AS return_note_count,
    ROUND(SUM(m.return_taxable), 2)::numeric(18,2) AS return_taxable,
    ROUND(SUM(m.return_cgst), 2)::numeric(18,2) AS return_cgst,
    ROUND(SUM(m.return_sgst), 2)::numeric(18,2) AS return_sgst,
    ROUND(SUM(m.return_igst), 2)::numeric(18,2) AS return_igst,
    ROUND(SUM(m.return_total), 2)::numeric(18,2) AS return_total,
    SUM(m.expiry_note_count)::int AS expiry_note_count,
    ROUND(SUM(m.expiry_taxable), 2)::numeric(18,2) AS expiry_taxable,
    ROUND(SUM(m.expiry_cgst), 2)::numeric(18,2) AS expiry_cgst,
    ROUND(SUM(m.expiry_sgst), 2)::numeric(18,2) AS expiry_sgst,
    ROUND(SUM(m.expiry_igst), 2)::numeric(18,2) AS expiry_igst,
    ROUND(SUM(m.expiry_total), 2)::numeric(18,2) AS expiry_total,
    ROUND(SUM(m.gross_taxable - m.return_taxable - m.expiry_taxable), 2)::numeric(18,2) AS net_taxable,
    ROUND(SUM(m.gross_cgst - m.return_cgst - m.expiry_cgst), 2)::numeric(18,2) AS net_cgst,
    ROUND(SUM(m.gross_sgst - m.return_sgst - m.expiry_sgst), 2)::numeric(18,2) AS net_sgst,
    ROUND(SUM(m.gross_igst - m.return_igst - m.expiry_igst), 2)::numeric(18,2) AS net_igst,
    ROUND(SUM(m.gross_total - m.return_total - m.expiry_total), 2)::numeric(18,2) AS net_total
FROM movements m
LEFT JOIN procurement.suppliers s ON s."Id" = m.supplier_id
GROUP BY
    m.tenant_id,
    m.doc_date,
    m.supplier_id,
    s."SupplierName",
    s."Gstin";

REVOKE ALL ON TABLE analytics.v_purchase_summary_supplier_daily FROM PUBLIC;

DO $$
BEGIN
    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'chandanala_app') THEN
        GRANT USAGE ON SCHEMA analytics TO chandanala_app;
        REVOKE ALL ON TABLE analytics.v_purchase_summary_supplier_daily FROM chandanala_app;
        GRANT SELECT ON TABLE analytics.v_purchase_summary_supplier_daily TO chandanala_app;
    END IF;
END $$;

COMMIT;
