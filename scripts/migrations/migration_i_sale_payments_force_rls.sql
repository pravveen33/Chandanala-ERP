-- Migration I: Additive operations.sale_payments table with FORCE ROW LEVEL SECURITY
--
-- Purpose:
--   Stores multi-mode split payment tender legs (CASH / UPI / CARD / CREDIT) per sale
--   with strict TenantId isolation and append-only grants for chandanala_app.
--
-- Safety:
--   - Additive and idempotent: safe to re-run.
--   - Does NOT modify existing operations.sales, finance.*, or core.* tables.
--   - Do NOT apply automatically; run as table owner (postgres).

BEGIN;

CREATE TABLE IF NOT EXISTS operations.sale_payments (
    id uuid PRIMARY KEY,
    tenant_id uuid NOT NULL DEFAULT NULLIF(current_setting('app.tenant_id', true), '')::uuid,
    sale_id uuid NOT NULL REFERENCES operations.sales("Id") ON DELETE CASCADE,
    tender_mode varchar(20) NOT NULL CHECK (tender_mode IN ('CASH', 'UPI', 'CARD', 'CREDIT')),
    amount numeric(18,2) NOT NULL CHECK (amount > 0),
    tendered_amount numeric(18,2) NULL CHECK (tendered_amount IS NULL OR tendered_amount >= amount),
    change_returned numeric(18,2) NOT NULL DEFAULT 0 CHECK (change_returned >= 0),
    reference_no varchar(100) NULL,
    created_utc timestamptz NOT NULL DEFAULT now()
);

CREATE INDEX IF NOT EXISTS ix_sale_payments_tenant_sale
    ON operations.sale_payments (tenant_id, sale_id);

ALTER TABLE operations.sale_payments ENABLE ROW LEVEL SECURITY;
ALTER TABLE operations.sale_payments FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS sale_payments_tenant_isolation ON operations.sale_payments;
CREATE POLICY sale_payments_tenant_isolation ON operations.sale_payments
    USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);

REVOKE ALL ON TABLE operations.sale_payments FROM PUBLIC;

DO $$
BEGIN
    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'chandanala_app') THEN
        GRANT SELECT, INSERT ON TABLE operations.sale_payments TO chandanala_app;
    END IF;
END $$;

COMMIT;
