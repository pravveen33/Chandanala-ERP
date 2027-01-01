-- Migration A (additive, nullable/default-safe, zero data loss)
--
-- Scope:
--   - public."Customers": add nullable tenant_id (uuid), is_on_hold (boolean NOT NULL DEFAULT false),
--     and index ix_customers_tenant_id.
--   - operations.sales: add nullable tenant_id (uuid), customer_id (uuid), channel (varchar(20)),
--     settlement_mode (varchar(20)), and index ix_sales_tenant_id.
--
-- Deliberately out of scope (Migration B / C):
--   - No backfills
--   - No NOT NULL enforcement on tenant_id yet
--   - No CHECK constraints on channel / settlement_mode yet
--   - No ENABLE / FORCE ROW LEVEL SECURITY yet

BEGIN;

ALTER TABLE public."Customers"
    ADD COLUMN IF NOT EXISTS tenant_id uuid NULL,
    ADD COLUMN IF NOT EXISTS is_on_hold boolean NOT NULL DEFAULT false;

CREATE INDEX IF NOT EXISTS ix_customers_tenant_id
    ON public."Customers" (tenant_id);

ALTER TABLE operations.sales
    ADD COLUMN IF NOT EXISTS tenant_id uuid NULL,
    ADD COLUMN IF NOT EXISTS customer_id uuid NULL,
    ADD COLUMN IF NOT EXISTS channel character varying(20) NULL,
    ADD COLUMN IF NOT EXISTS settlement_mode character varying(20) NULL;

CREATE INDEX IF NOT EXISTS ix_sales_tenant_id
    ON operations.sales (tenant_id);

COMMIT;
