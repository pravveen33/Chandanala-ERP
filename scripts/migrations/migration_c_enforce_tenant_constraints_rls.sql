-- Migration C: Enforce NOT NULL, CHECK constraints, and FORCE ROW LEVEL SECURITY
--
-- Preconditions:
--   - Migrations A and B already applied on chandanala_erp.
--   - Zero NULL tenant_id rows on public."Customers" and operations.sales.
--   - Zero NULL/invalid channel or settlement_mode rows on operations.sales.
--
-- Safety:
--   - Idempotent (safe to re-run): drops/recreates named policies and checks pg_constraint before adding CHECKs.
--   - Fail-closed: policies bind strictly to NULLIF(current_setting('app.tenant_id', true), '')::uuid.

BEGIN;

-- 1. Pre-flight data integrity assertions (abort immediately if any row is invalid)
DO $$
DECLARE
    v_bad_count bigint;
BEGIN
    SELECT COUNT(*) INTO v_bad_count FROM public."Customers" WHERE tenant_id IS NULL;
    IF v_bad_count > 0 THEN
        RAISE EXCEPTION 'Cannot enforce NOT NULL: public."Customers" has % row(s) with NULL tenant_id.', v_bad_count;
    END IF;

    SELECT COUNT(*) INTO v_bad_count FROM operations.sales WHERE tenant_id IS NULL;
    IF v_bad_count > 0 THEN
        RAISE EXCEPTION 'Cannot enforce NOT NULL: operations.sales has % row(s) with NULL tenant_id.', v_bad_count;
    END IF;

    SELECT COUNT(*) INTO v_bad_count
    FROM operations.sales
    WHERE channel IS NULL OR channel NOT IN ('RETAIL', 'WHOLESALE');
    IF v_bad_count > 0 THEN
        RAISE EXCEPTION 'Cannot enforce channel constraint: operations.sales has % invalid/NULL row(s).', v_bad_count;
    END IF;

    SELECT COUNT(*) INTO v_bad_count
    FROM operations.sales
    WHERE settlement_mode IS NULL OR settlement_mode NOT IN ('CASH', 'CREDIT', 'ADVANCE');
    IF v_bad_count > 0 THEN
        RAISE EXCEPTION 'Cannot enforce settlement_mode constraint: operations.sales has % invalid/NULL row(s).', v_bad_count;
    END IF;
END $$;

-- 2. Enforce NOT NULL constraints
ALTER TABLE public."Customers"
    ALTER COLUMN tenant_id SET NOT NULL;

ALTER TABLE operations.sales
    ALTER COLUMN tenant_id SET NOT NULL,
    ALTER COLUMN channel SET NOT NULL,
    ALTER COLUMN settlement_mode SET NOT NULL;

-- 3. Add idempotent CHECK constraints on operations.sales
DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1
        FROM pg_constraint c
        JOIN pg_class t ON t.oid = c.conrelid
        JOIN pg_namespace n ON n.oid = t.relnamespace
        WHERE n.nspname = 'operations'
          AND t.relname = 'sales'
          AND c.conname = 'ck_sales_channel'
    ) THEN
        ALTER TABLE operations.sales
            ADD CONSTRAINT ck_sales_channel CHECK (channel IN ('RETAIL', 'WHOLESALE'));
    END IF;

    IF NOT EXISTS (
        SELECT 1
        FROM pg_constraint c
        JOIN pg_class t ON t.oid = c.conrelid
        JOIN pg_namespace n ON n.oid = t.relnamespace
        WHERE n.nspname = 'operations'
          AND t.relname = 'sales'
          AND c.conname = 'ck_sales_settlement_mode'
    ) THEN
        ALTER TABLE operations.sales
            ADD CONSTRAINT ck_sales_settlement_mode CHECK (settlement_mode IN ('CASH', 'CREDIT', 'ADVANCE'));
    END IF;
END $$;

-- 4. Enable and FORCE Row-Level Security with fail-closed tenant policies
ALTER TABLE public."Customers" ENABLE ROW LEVEL SECURITY;
ALTER TABLE public."Customers" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS customers_tenant_isolation ON public."Customers";
CREATE POLICY customers_tenant_isolation ON public."Customers"
    USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);

ALTER TABLE operations.sales ENABLE ROW LEVEL SECURITY;
ALTER TABLE operations.sales FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS sales_tenant_isolation ON operations.sales;
CREATE POLICY sales_tenant_isolation ON operations.sales
    USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);

COMMIT;
