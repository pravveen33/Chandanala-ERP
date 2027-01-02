-- Migration D (PR 1): Additive tenant_id + FORCE ROW LEVEL SECURITY
-- on 9 operations.* child tables and compliance.* tables.
--
-- Pattern: matches migration_c_enforce_tenant_constraints_rls.sql
--          (sales_tenant_isolation / customers_tenant_isolation).
-- Safety:
--   - Does NOT touch core.* tables (handled in a separate PR).
--   - Does NOT drop or alter legacy public."Sales" or public."SaleItems".
--   - Idempotent: IF NOT EXISTS on columns/indexes; DROP POLICY IF EXISTS before CREATE POLICY.
--   - Fail-closed: DEFAULT NULLIF(current_setting('app.tenant_id', true), '')::uuid
--     so unauthenticated/unset sessions cannot read or insert rows.
--   - Aborts immediately if any table already contains rows with NULL tenant_id
--     (avoids touching compliance.* immutability triggers).

BEGIN;

-- 1. Add nullable tenant_id with session-bound fail-closed default
DO $$
DECLARE
    v_tbl text;
    v_tables text[] := ARRAY[
        'operations.sale_items',
        'operations.invoice_sequences',
        'operations.sales_returns',
        'operations.sales_return_items',
        'compliance.schedule_h1_register',
        'compliance.schedule_x_records',
        'compliance."Prescriptions"',
        'compliance."PrescriptionLines"',
        'compliance."ComplianceAuditEvents"'
    ];
BEGIN
    FOREACH v_tbl IN ARRAY v_tables
    LOOP
        EXECUTE format(
            'ALTER TABLE %s ADD COLUMN IF NOT EXISTS tenant_id uuid DEFAULT NULLIF(current_setting(''app.tenant_id'', true), '''')::uuid',
            v_tbl);
    END LOOP;
END $$;

-- 2. Pre-flight assertion: abort if any row has NULL tenant_id
DO $$
DECLARE
    v_tbl text;
    v_nulls bigint;
    v_tables text[] := ARRAY[
        'operations.sale_items',
        'operations.invoice_sequences',
        'operations.sales_returns',
        'operations.sales_return_items',
        'compliance.schedule_h1_register',
        'compliance.schedule_x_records',
        'compliance."Prescriptions"',
        'compliance."PrescriptionLines"',
        'compliance."ComplianceAuditEvents"'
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

-- 3. Enforce NOT NULL, session-bound default, tenant_id indexes, ENABLE + FORCE RLS, and policies
DO $$
DECLARE
    v_item record;
BEGIN
    FOR v_item IN
        SELECT * FROM (VALUES
            ('operations', 'sale_items',            'ix_sale_items_tenant_id',              'sale_items_tenant_isolation'),
            ('operations', 'invoice_sequences',     'ix_invoice_sequences_tenant_id',       'invoice_sequences_tenant_isolation'),
            ('operations', 'sales_returns',         'ix_sales_returns_tenant_id',           'sales_returns_tenant_isolation'),
            ('operations', 'sales_return_items',    'ix_sales_return_items_tenant_id',      'sales_return_items_tenant_isolation'),
            ('compliance', 'schedule_h1_register',  'ix_schedule_h1_register_tenant_id',    'schedule_h1_register_tenant_isolation'),
            ('compliance', 'schedule_x_records',    'ix_schedule_x_records_tenant_id',      'schedule_x_records_tenant_isolation'),
            ('compliance', 'Prescriptions',         'ix_prescriptions_tenant_id',           'prescriptions_tenant_isolation'),
            ('compliance', 'PrescriptionLines',     'ix_prescription_lines_tenant_id',      'prescription_lines_tenant_isolation'),
            ('compliance', 'ComplianceAuditEvents', 'ix_compliance_audit_events_tenant_id', 'compliance_audit_events_tenant_isolation')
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
