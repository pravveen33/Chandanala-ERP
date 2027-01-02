-- Migration E (pos-4): Additive core.store_settings with FORCE ROW LEVEL SECURITY
--
-- Purpose:
--   Stores tenant-scoped POS/store feature preferences (starting with the /add toggle)
--   with fail-closed defaults and strict TenantId row-level security.
--
-- Safety:
--   - Additive and idempotent: safe to re-run.
--   - Does NOT modify existing core.*, operations.*, compliance.*, or public.* tables.
--   - Do NOT apply automatically without review.

BEGIN;

CREATE TABLE IF NOT EXISTS core.store_settings (
    tenant_id uuid PRIMARY KEY DEFAULT NULLIF(current_setting('app.tenant_id', true), '')::uuid,
    allow_quick_add_enabled boolean NOT NULL DEFAULT false,
    updated_at_utc timestamptz NOT NULL DEFAULT now(),
    updated_by_user_id uuid NULL,
    updated_by_role varchar(64) NULL
);

ALTER TABLE core.store_settings ENABLE ROW LEVEL SECURITY;
ALTER TABLE core.store_settings FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS store_settings_tenant_isolation ON core.store_settings;
CREATE POLICY store_settings_tenant_isolation ON core.store_settings
    USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);

DO $$
BEGIN
    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'chandanala_app') THEN
        GRANT SELECT, INSERT, UPDATE ON TABLE core.store_settings TO chandanala_app;
        REVOKE DELETE ON TABLE core.store_settings FROM chandanala_app;
    END IF;
END $$;

COMMIT;
