-- age-1: Fail-closed Wholesale Receivables Aging View (PostgreSQL 17)
--
-- Schema reality check (chandanala_erp):
--   - Neither `wholesale.customers` nor `sales.wholesale_invoices` exists yet.
--   - Existing equivalent tables are `public."Customers"` and `operations.sales`.
--   - Neither table currently has a `tenant_id` column or FORCE RLS enabled
--     (relrowsecurity = false, relforcerowsecurity = false).
--   - Therefore, this view uses `WITH (security_invoker = true)` and explicitly
--     fails closed whenever `app.tenant_id` is unset/blank so callers receive 0 rows.
--
-- Usage:
--   SELECT set_config('app.tenant_id', '<tenant-uuid>', true);
--   SELECT * FROM analytics.v_wholesale_receivables_aging;

CREATE SCHEMA IF NOT EXISTS analytics;

DROP VIEW IF EXISTS analytics.v_wholesale_receivables_aging;

CREATE VIEW analytics.v_wholesale_receivables_aging
WITH (security_invoker = true) AS
WITH tenant_ctx AS (
    SELECT NULLIF(current_setting('app.tenant_id', true), '')::uuid AS tenant_id
),
credit_invoices AS (
    SELECT
        t.tenant_id,
        c."Id" AS customer_id,
        c."CustomerCode" AS customer_code,
        c."FullName" AS customer_name,
        c."CreditLimit" AS credit_limit,
        GREATEST(COALESCE(c."PaymentTermsDays", 0), 0) AS payment_terms_days,
        s."Id" AS sale_id,
        s."GrandTotal" AS open_amount,
        (s."SaleDate" + GREATEST(COALESCE(c."PaymentTermsDays", 0), 0))::date AS due_date,
        GREATEST(
            (CURRENT_DATE - (s."SaleDate" + GREATEST(COALESCE(c."PaymentTermsDays", 0), 0))::date),
            0
        ) AS days_overdue
    FROM tenant_ctx t
    JOIN public."Customers" c
        ON c."IsActive" = TRUE
       AND c."CustomerType" IN ('Wholesale', 'B2B', 'Distributor')
    JOIN operations.sales s
        ON s."Status" = 'Completed'
       AND LOWER(s."PaymentMode") = 'credit'
       AND (
           (s."CustomerPhone" IS NOT NULL AND s."CustomerPhone" <> '' AND s."CustomerPhone" = c."PhoneNumber")
           OR (s."CustomerName" IS NOT NULL AND LOWER(BTRIM(s."CustomerName")) = LOWER(BTRIM(c."FullName")))
       )
    WHERE t.tenant_id IS NOT NULL
)
SELECT
    ci.tenant_id,
    ci.customer_id,
    ci.customer_code,
    ci.customer_name,
    ci.credit_limit,
    ci.payment_terms_days,
    COUNT(ci.sale_id)::int AS open_invoice_count,
    ROUND(COALESCE(SUM(ci.open_amount), 0), 2) AS total_receivable,
    ROUND(COALESCE(SUM(CASE WHEN ci.days_overdue = 0 THEN ci.open_amount ELSE 0 END), 0), 2) AS bucket_current,
    ROUND(COALESCE(SUM(CASE WHEN ci.days_overdue BETWEEN 1 AND 30 THEN ci.open_amount ELSE 0 END), 0), 2) AS bucket_0_30,
    ROUND(COALESCE(SUM(CASE WHEN ci.days_overdue BETWEEN 31 AND 60 THEN ci.open_amount ELSE 0 END), 0), 2) AS bucket_31_60,
    ROUND(COALESCE(SUM(CASE WHEN ci.days_overdue BETWEEN 61 AND 90 THEN ci.open_amount ELSE 0 END), 0), 2) AS bucket_61_90,
    ROUND(COALESCE(SUM(CASE WHEN ci.days_overdue > 90 THEN ci.open_amount ELSE 0 END), 0), 2) AS bucket_90_plus,
    MIN(ci.due_date) AS oldest_due_date,
    MAX(ci.days_overdue)::int AS max_days_overdue
FROM credit_invoices ci
GROUP BY
    ci.tenant_id,
    ci.customer_id,
    ci.customer_code,
    ci.customer_name,
    ci.credit_limit,
    ci.payment_terms_days;

COMMENT ON VIEW analytics.v_wholesale_receivables_aging IS
    'Fail-closed wholesale receivables aging view (security_invoker = true). Returns 0 rows when app.tenant_id is unset.';
