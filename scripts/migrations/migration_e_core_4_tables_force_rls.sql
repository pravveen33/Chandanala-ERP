-- Migration E (Option b): Additive tenant_id + FORCE ROW LEVEL SECURITY
-- on 4 core.* tables (leaving core.organization_profiles untouched for now).
--
-- Target tables (4):
--   1. core.module_toggles (10 rows)
--   2. core.module_toggle_audit_logs (3 rows)
--   3. core.print_configurations (0 rows)
--   4. core.printer_profiles (0 rows)
--
-- Safety:
--   - Does NOT touch core.organization_profiles, public."Sales", or public."SaleItems".
--   - Idempotent: IF NOT EXISTS on columns/indexes; DROP POLICY IF EXISTS before CREATE POLICY.
--   - Fail-closed: USING and WITH CHECK bind strictly to NULLIF(current_setting('app.tenant_id', true), '')::uuid.
--   - Do NOT apply automatically; run as table owner (postgres).

BEGIN;

-- 1. Add nullable tenant_id with session-bound fail-closed default
DO $$
DECLARE
    v_tbl text;
    v_tables text[] := ARRAY[
        'core.module_toggles',
        'core.module_toggle_audit_logs',
        'core.print_configurations',
        'core.printer_profiles'
    ];
BEGIN
    FOREACH v_tbl IN ARRAY v_tables
    LOOP
        EXECUTE format(
            'ALTER TABLE %s ADD COLUMN IF NOT EXISTS tenant_id uuid DEFAULT NULLIF(current_setting(''app.tenant_id'', true), '''')::uuid',
            v_tbl);
    END LOOP;
END $$;

-- 2. Deterministic backfill to the sole core.organization_profiles."Id" (abort if count <> 1)
DO $$
DECLARE
    v_org_count bigint;
    v_tenant_id uuid;
BEGIN
    SELECT COUNT(*) INTO v_org_count FROM core.organization_profiles;
    IF v_org_count <> 1 THEN
        RAISE EXCEPTION 'Expected exactly 1 row in core.organization_profiles for deterministic backfill; found %.', v_org_count;
    END IF;

    SELECT "Id" INTO v_tenant_id FROM core.organization_profiles LIMIT 1;

    UPDATE core.module_toggles
    SET tenant_id = v_tenant_id
    WHERE tenant_id IS NULL;

    UPDATE core.module_toggle_audit_logs
    SET tenant_id = v_tenant_id
    WHERE tenant_id IS NULL;
END $$;

-- 3. Pre-flight assertion: abort if any row still has NULL tenant_id
DO $$
DECLARE
    v_tbl text;
    v_nulls bigint;
    v_tables text[] := ARRAY[
        'core.module_toggles',
        'core.module_toggle_audit_logs',
        'core.print_configurations',
        'core.printer_profiles'
    ];
BEGIN
    FOREACH v_tbl IN ARRAY v_tables
    LOOP
        EXECUTE format('SELECT COUNT(*) FROM %s WHERE tenant_id IS NULL', v_tbl) INTO v_nulls;
        IF v_nulls > 0 THEN
            RAISE EXCEPTION 'Cannot enforce NOT NULL: % has % row(s) with NULL tenant_id.', v_tbl, v_nulls;
        END IF;
    END LOOP;
END $$;

-- 4. Enforce NOT NULL, session-bound default, tenant_id indexes, ENABLE + FORCE RLS, and policies
DO $$
DECLARE
    v_item record;
BEGIN
    FOR v_item IN
        SELECT * FROM (VALUES
            ('core', 'module_toggles',           'ix_module_toggles_tenant_id',           'module_toggles_tenant_isolation'),
            ('core', 'module_toggle_audit_logs', 'ix_module_toggle_audit_logs_tenant_id', 'module_toggle_audit_logs_tenant_isolation'),
            ('core', 'print_configurations',     'ix_print_configurations_tenant_id',     'print_configurations_tenant_isolation'),
            ('core', 'printer_profiles',         'ix_printer_profiles_tenant_id',         'printer_profiles_tenant_isolation')
        ) AS t(schema_name, table_name, index_name, policy_name)
    LOOP
        EXECUTE format(
            'ALTER TABLE %I.%I ALTER COLUMN tenant_id SET DEFAULT NULLIF(current_setting(''app.tenant_id'', true), '''')::uuid, ALTER COLUMN tenant_id SET NOT NULL',
            v_item.schema_name, v_item.table_name);

        EXECUTE format(
            'CREATE INDEX IF NOT EXISTS %I ON %I.%I (tenant_id)',
            v_item.index_name, v_item.schema_name, v_item.table_name);

        EXECUTE format('ALTER TABLE %I.%I ENABLE ROW LEVEL SECURITY', v_item.schema_name, v_item.table_name);
        EXECUTE format('ALTER TABLE %I.%I FORCE ROW LEVEL SECURITY', v_item.schema_name, v_item.table_name);

        EXECUTE format('DROP POLICY IF EXISTS %I ON %I.%I', v_item.policy_name, v_item.schema_name, v_item.table_name);
        EXECUTE format(
            'CREATE POLICY %I ON %I.%I USING (tenant_id = NULLIF(current_setting(''app.tenant_id'', true), '''')::uuid) WITH CHECK (tenant_id = NULLIF(current_setting(''app.tenant_id'', true), '''')::uuid)',
            v_item.policy_name, v_item.schema_name, v_item.table_name);
    END LOOP;
END $$;

COMMIT;
