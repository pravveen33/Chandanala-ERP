-- Migration G: Additive GSTR-1 schema columns, indexes, and security_invoker views
--
-- Safety:
--   - Additive and idempotent: IF NOT EXISTS on all columns/indexes; CREATE OR REPLACE VIEW.
--   - Does NOT modify existing FORCE RLS policies or core.* tables.
--   - Does NOT apply automatically; review before executing as table owner (postgres).
--   - All numeric/monetary columns use numeric(18,2) (zero float/double/real).
--   - All analytics views enforce WITH (security_invoker = true) so base-table FORCE RLS applies.

BEGIN;

-- 1. Additive snapshot columns on operations.sales
ALTER TABLE operations.sales
    ADD COLUMN IF NOT EXISTS customer_gstin varchar(15) NULL,
    ADD COLUMN IF NOT EXISTS place_of_supply varchar(2) NULL,
    ADD COLUMN IF NOT EXISTS is_inter_state boolean NOT NULL DEFAULT false,
    ADD COLUMN IF NOT EXISTS cgst_amount numeric(18,2) NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS sgst_amount numeric(18,2) NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS igst_amount numeric(18,2) NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS cess_amount numeric(18,2) NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS doctor_reg_no varchar(64) NULL;

-- 2. Additive snapshot columns on operations.sale_items
ALTER TABLE operations.sale_items
    ADD COLUMN IF NOT EXISTS hsn_code varchar(16) NULL,
    ADD COLUMN IF NOT EXISTS uqc varchar(16) NULL,
    ADD COLUMN IF NOT EXISTS taxable_value numeric(18,2) NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS cgst_amount numeric(18,2) NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS sgst_amount numeric(18,2) NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS igst_amount numeric(18,2) NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS cess_amount numeric(18,2) NOT NULL DEFAULT 0;

-- 3. Optional expiry_date snapshot on compliance statutory registers
ALTER TABLE compliance.schedule_h1_register
    ADD COLUMN IF NOT EXISTS expiry_date date NULL;

ALTER TABLE compliance.schedule_x_records
    ADD COLUMN IF NOT EXISTS expiry_date date NULL;

-- 4. Performance & multi-tenant sequence uniqueness indexes
CREATE INDEX IF NOT EXISTS ix_sales_tenant_date_status
    ON operations.sales (tenant_id, "SaleDate", "Status");

CREATE INDEX IF NOT EXISTS ix_sale_items_tenant_hsn_gst
    ON operations.sale_items (tenant_id, hsn_code, "GstPercentage");

CREATE UNIQUE INDEX IF NOT EXISTS ux_invoice_sequences_tenant_prefix_period
    ON operations.invoice_sequences (tenant_id, "Prefix", "PeriodKey");

-- 5. GSTR-1 analytics views (security_invoker = true)

-- Table 4: B2B invoices (Completed sales with non-blank customer_gstin)
CREATE OR REPLACE VIEW analytics.v_gstr1_table_4_b2b
WITH (security_invoker = true) AS
SELECT
    s.tenant_id,
    date_trunc('month', s."SaleDate")::date AS return_month,
    s."Id" AS sale_id,
    s."InvoiceNumber" AS invoice_number,
    s."SaleDate" AS invoice_date,
    TRIM(s.customer_gstin) AS customer_gstin,
    COALESCE(NULLIF(TRIM(s.place_of_supply), ''), '') AS place_of_supply,
    s.is_inter_state,
    ROUND(s."Subtotal", 2) AS taxable_value,
    ROUND(s.cgst_amount, 2) AS cgst_amount,
    ROUND(s.sgst_amount, 2) AS sgst_amount,
    ROUND(s.igst_amount, 2) AS igst_amount,
    ROUND(s.cess_amount, 2) AS cess_amount,
    ROUND(s."GrandTotal" - s."RoundOff", 2) AS invoice_value_ex_roundoff
FROM operations.sales s
WHERE s."Status" = 'Completed'
  AND NULLIF(TRIM(s.customer_gstin), '') IS NOT NULL;

-- Table 7: B2C Small summary (Completed sales without customer_gstin)
CREATE OR REPLACE VIEW analytics.v_gstr1_table_7_b2cs
WITH (security_invoker = true) AS
SELECT
    s.tenant_id,
    date_trunc('month', s."SaleDate")::date AS return_month,
    s.channel,
    COALESCE(NULLIF(TRIM(s.place_of_supply), ''), '') AS place_of_supply,
    si."GstPercentage" AS gst_rate,
    ROUND(SUM(si.taxable_value), 2) AS taxable_value,
    ROUND(SUM(si.cgst_amount), 2) AS cgst_amount,
    ROUND(SUM(si.sgst_amount), 2) AS sgst_amount,
    ROUND(SUM(si.igst_amount), 2) AS igst_amount,
    ROUND(SUM(si.cess_amount), 2) AS cess_amount
FROM operations.sales s
JOIN operations.sale_items si
  ON si."SaleId" = s."Id"
 AND si.tenant_id = s.tenant_id
WHERE s."Status" = 'Completed'
  AND NULLIF(TRIM(s.customer_gstin), '') IS NULL
GROUP BY
    s.tenant_id,
    date_trunc('month', s."SaleDate")::date,
    s.channel,
    COALESCE(NULLIF(TRIM(s.place_of_supply), ''), ''),
    si."GstPercentage";

-- Table 12: HSN-wise summary (Completed sales, excludes bill-level RoundOff)
CREATE OR REPLACE VIEW analytics.v_gstr1_table_12_hsn
WITH (security_invoker = true) AS
SELECT
    s.tenant_id,
    date_trunc('month', s."SaleDate")::date AS return_month,
    COALESCE(NULLIF(TRIM(si.hsn_code), ''), 'UNMAPPED') AS hsn_code,
    COALESCE(NULLIF(TRIM(si.uqc), ''), 'OTH') AS uqc,
    si."GstPercentage" AS gst_rate,
    SUM(si."Quantity")::numeric(18,2) AS total_quantity,
    ROUND(SUM(si.taxable_value), 2) AS taxable_value,
    ROUND(SUM(si.cgst_amount), 2) AS cgst_amount,
    ROUND(SUM(si.sgst_amount), 2) AS sgst_amount,
    ROUND(SUM(si.igst_amount), 2) AS igst_amount,
    ROUND(SUM(si.cess_amount), 2) AS cess_amount,
    ROUND(SUM(si.taxable_value + si.cgst_amount + si.sgst_amount + si.igst_amount + si.cess_amount), 2) AS total_value
FROM operations.sales s
JOIN operations.sale_items si
  ON si."SaleId" = s."Id"
 AND si.tenant_id = s.tenant_id
WHERE s."Status" = 'Completed'
GROUP BY
    s.tenant_id,
    date_trunc('month', s."SaleDate")::date,
    COALESCE(NULLIF(TRIM(si.hsn_code), ''), 'UNMAPPED'),
    COALESCE(NULLIF(TRIM(si.uqc), ''), 'OTH'),
    si."GstPercentage";

-- Table 13: Documents issued (excludes Draft; tracks Completed + Cancelled)
CREATE OR REPLACE VIEW analytics.v_gstr1_table_13_docs
WITH (security_invoker = true) AS
SELECT
    s.tenant_id,
    date_trunc('month', s."SaleDate")::date AS return_month,
    'Invoices for outward supply'::text AS document_type,
    MIN(s."InvoiceNumber") AS serial_from,
    MAX(s."InvoiceNumber") AS serial_to,
    COUNT(*)::integer AS total_issued,
    COUNT(*) FILTER (WHERE s."Status" = 'Cancelled')::integer AS cancelled_count,
    COUNT(*) FILTER (WHERE s."Status" = 'Completed')::integer AS net_issued
FROM operations.sales s
WHERE s."Status" IN ('Completed', 'Cancelled')
GROUP BY
    s.tenant_id,
    date_trunc('month', s."SaleDate")::date;

-- 6. Lock down view grants (least privilege)
REVOKE ALL ON TABLE analytics.v_gstr1_table_4_b2b FROM PUBLIC;
REVOKE ALL ON TABLE analytics.v_gstr1_table_7_b2cs FROM PUBLIC;
REVOKE ALL ON TABLE analytics.v_gstr1_table_12_hsn FROM PUBLIC;
REVOKE ALL ON TABLE analytics.v_gstr1_table_13_docs FROM PUBLIC;

DO $$
BEGIN
    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'chandanala_app') THEN
        GRANT SELECT ON TABLE analytics.v_gstr1_table_4_b2b TO chandanala_app;
        GRANT SELECT ON TABLE analytics.v_gstr1_table_7_b2cs TO chandanala_app;
        GRANT SELECT ON TABLE analytics.v_gstr1_table_12_hsn TO chandanala_app;
        GRANT SELECT ON TABLE analytics.v_gstr1_table_13_docs TO chandanala_app;
    END IF;
END $$;

COMMIT;
