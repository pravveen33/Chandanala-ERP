-- Migration F: FORCE ROW LEVEL SECURITY for core.organization_profiles
-- with narrow SECURITY DEFINER pre-login / signup lookup functions.
--
-- Safety:
--   - Idempotent: safe to re-run.
--   - Does NOT apply automatically; run as table owner (postgres).
--   - Does NOT alter legacy public."Sales", public."SaleItems", or already-hardened tables.
--   - Fail-closed: USING and WITH CHECK bind strictly to NULLIF(current_setting('app.tenant_id', true), '')::uuid.
--   - SECURITY DEFINER functions pin search_path = core, pg_catalog, return only uuid / boolean,
--     REVOKE ALL FROM PUBLIC, and GRANT EXECUTE solely to chandanala_app.

BEGIN;

-- 1. Add nullable tenant_id with session-bound fail-closed default
ALTER TABLE core.organization_profiles
    ADD COLUMN IF NOT EXISTS tenant_id uuid DEFAULT NULLIF(current_setting('app.tenant_id', true), '')::uuid;

-- 2. Deterministically backfill sole existing row so tenant_id = "Id" (abort if <> 1 and any NULL exists)
DO $$
DECLARE
    v_total bigint;
    v_nulls bigint;
BEGIN
    SELECT COUNT(*) INTO v_nulls FROM core.organization_profiles WHERE tenant_id IS NULL;
    IF v_nulls > 0 THEN
        SELECT COUNT(*) INTO v_total FROM core.organization_profiles;
        IF v_total <> 1 THEN
            RAISE EXCEPTION 'Expected exactly 1 row in core.organization_profiles when backfilling NULL tenant_id; found %.', v_total;
        END IF;

        UPDATE core.organization_profiles
        SET tenant_id = "Id"
        WHERE tenant_id IS NULL;
    END IF;
END $$;

-- 3. Assert 0 NULLs, enforce NOT NULL + default, create index
DO $$
DECLARE
    v_nulls bigint;
BEGIN
    SELECT COUNT(*) INTO v_nulls FROM core.organization_profiles WHERE tenant_id IS NULL;
    IF v_nulls > 0 THEN
        RAISE EXCEPTION 'Cannot enforce NOT NULL: core.organization_profiles has % row(s) with NULL tenant_id.', v_nulls;
    END IF;
END $$;

ALTER TABLE core.organization_profiles
    ALTER COLUMN tenant_id SET DEFAULT NULLIF(current_setting('app.tenant_id', true), '')::uuid,
    ALTER COLUMN tenant_id SET NOT NULL;

CREATE INDEX IF NOT EXISTS ix_organization_profiles_tenant_id
    ON core.organization_profiles (tenant_id);

-- 4. Narrow read-only SECURITY DEFINER lookup functions (pinned search_path, zero row leakage)
CREATE OR REPLACE FUNCTION core.resolve_login_tenant_id(p_user_id uuid)
RETURNS uuid
LANGUAGE plpgsql
STABLE
SECURITY DEFINER
SET search_path = core, pg_catalog
AS $$
DECLARE
    v_tenant_id uuid;
    v_org_count bigint;
BEGIN
    SELECT o."Id" INTO v_tenant_id
    FROM core.organization_profiles o
    WHERE o."OwnerUserId" = p_user_id
    LIMIT 1;

    IF v_tenant_id IS NOT NULL THEN
        RETURN v_tenant_id;
    END IF;

    -- Single-tenant fallback for non-owner staff; fails closed (NULL) if multiple orgs exist.
    SELECT COUNT(*) INTO v_org_count FROM core.organization_profiles;
    IF v_org_count = 1 THEN
        SELECT o."Id" INTO v_tenant_id FROM core.organization_profiles o LIMIT 1;
        RETURN v_tenant_id;
    END IF;

    RETURN NULL;
END;
$$;

CREATE OR REPLACE FUNCTION core.organization_gstin_exists(p_gstin text)
RETURNS boolean
LANGUAGE sql
STABLE
SECURITY DEFINER
SET search_path = core, pg_catalog
AS $$
    SELECT EXISTS (
        SELECT 1
        FROM core.organization_profiles o
        WHERE o."Gstin" IS NOT NULL
          AND p_gstin IS NOT NULL
          AND UPPER(TRIM(o."Gstin")) = UPPER(TRIM(p_gstin))
    );
$$;

REVOKE ALL ON FUNCTION core.resolve_login_tenant_id(uuid) FROM PUBLIC;
REVOKE ALL ON FUNCTION core.organization_gstin_exists(text) FROM PUBLIC;

DO $$
BEGIN
    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'chandanala_app') THEN
        GRANT EXECUTE ON FUNCTION core.resolve_login_tenant_id(uuid) TO chandanala_app;
        GRANT EXECUTE ON FUNCTION core.organization_gstin_exists(text) TO chandanala_app;
    END IF;
END $$;

-- 5. Enable and FORCE Row-Level Security with fail-closed tenant policy
ALTER TABLE core.organization_profiles ENABLE ROW LEVEL SECURITY;
ALTER TABLE core.organization_profiles FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS organization_profiles_tenant_isolation ON core.organization_profiles;
CREATE POLICY organization_profiles_tenant_isolation ON core.organization_profiles
    USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);

COMMIT;
