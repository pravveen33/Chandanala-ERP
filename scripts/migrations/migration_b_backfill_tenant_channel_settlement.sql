-- Migration B (deterministic, idempotent backfill — zero schema locking/FORCE RLS)
--
-- Precondition:
--   - Migration A (`migration_a_add_tenant_channel_settlement.sql`) already applied.
--   - Exactly one live tenant row exists in `core.organization_profiles`.
--
-- Deliberately out of scope (Migration C):
--   - No `SET NOT NULL` on tenant_id yet
--   - No `CHECK` constraints on channel / settlement_mode yet
--   - No `ENABLE / FORCE ROW LEVEL SECURITY` yet

BEGIN;

DO $$
DECLARE
    v_org_count integer;
    v_tenant_id uuid;
BEGIN
    SELECT COUNT(*) INTO v_org_count FROM core.organization_profiles;
    IF v_org_count <> 1 THEN
        RAISE EXCEPTION 'Expected exactly 1 row in core.organization_profiles, found %', v_org_count;
    END IF;

    SELECT "Id" INTO v_tenant_id FROM core.organization_profiles LIMIT 1;

    -- 1. Backfill public."Customers".tenant_id where NULL
    UPDATE public."Customers"
    SET tenant_id = v_tenant_id
    WHERE tenant_id IS NULL;

    -- 2. Backfill operations.sales.tenant_id where NULL
    UPDATE operations.sales
    SET tenant_id = v_tenant_id
    WHERE tenant_id IS NULL;

    -- 3. Backfill operations.sales.settlement_mode where NULL
    UPDATE operations.sales
    SET settlement_mode = CASE
        WHEN LOWER(BTRIM(COALESCE("PaymentMode", ''))) = 'credit' THEN 'CREDIT'
        ELSE 'CASH'
    END
    WHERE settlement_mode IS NULL;

    -- 4. Backfill operations.sales.channel where NULL
    UPDATE operations.sales s
    SET channel = CASE
        WHEN EXISTS (
            SELECT 1
            FROM public."Customers" c
            WHERE c."CustomerType" IN ('Wholesale', 'B2B', 'Distributor')
              AND (
                  (s.customer_id IS NOT NULL AND c."Id" = s.customer_id)
                  OR (s."CustomerPhone" IS NOT NULL AND BTRIM(s."CustomerPhone") <> '' AND c."PhoneNumber" = s."CustomerPhone")
                  OR (s."CustomerName" IS NOT NULL AND LOWER(BTRIM(c."FullName")) = LOWER(BTRIM(s."CustomerName")))
              )
        ) THEN 'WHOLESALE'
        ELSE 'RETAIL'
    END
    WHERE s.channel IS NULL;
END $$;

COMMIT;
